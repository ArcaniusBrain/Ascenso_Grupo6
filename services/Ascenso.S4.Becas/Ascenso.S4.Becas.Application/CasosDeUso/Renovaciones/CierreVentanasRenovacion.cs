using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>Resultado de una corrida del cierre de ventanas de renovación.</summary>
public sealed record ResultadoCierreRenovacion(int Inactivadas, int Omitidas, int VentanasCompletadas);

/// <summary>
/// Proceso programado del cierre de ventanas de renovación (RF-26, HU-26.2, R38; DDD-08: único disparador de
/// Activa → Inactiva por no renovar). Por cada ventana cuyo día de cierre ya pasó (UTC-4) y que no completó el cierre,
/// recorre en páginas las becas candidatas y las inactiva una por una, cada una en su propia transacción con su
/// <see cref="RegistroDecision"/> INACTIVACION automático y <c>BecaInactivada.v1</c>. Es idempotente y reanudable: el
/// dominio no vuelve a inactivar una beca ya Inactiva. Marca la ventana completada solo cuando no quedan solicitudes
/// pendientes ni candidatas, para inactivar en una corrida posterior las becas rechazadas después del cierre.
/// No depende de Hangfire: Infrastructure lo agenda como tarea recurrente (Anexo A HU-26.2).
/// </summary>
public sealed class ProcesarCierreVentanasRenovacionJob(
    IConsultaCierreRenovacion consultas,
    IVentanaRenovacionRepository ventanas,
    IBecaRepository becas,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
{
    public const string NombreEventoIntegracion = "BecaInactivada.v1";
    public const int TamanoPagina = 100;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoCierreRenovacion> EjecutarAsync(CancellationToken ct = default)
    {
        var ahoraUtc = reloj.AhoraUtc;
        var inactivadas = 0;
        var omitidas = 0;
        var completadas = 0;

        foreach (var ventanaId in await consultas.ListarVentanasPorCompletarAsync(ahoraUtc, ct))
        {
            var ventana = await ventanas.ObtenerPorIdAsync(ventanaId, ct);
            if (ventana is null || !ventana.EstaCerrada(ahoraUtc) || ventana.CierreCompletadoUtc is not null)
            {
                continue;
            }

            var programaId = ventana.ProgramaId;
            var periodo = ventana.Periodo;
            var omitidasVentana = 0;
            Guid? despuesDe = null;

            while (true)
            {
                var pagina = await consultas.ListarIdsCandidatasInactivacionAsync(programaId, periodo.Valor, despuesDe, TamanoPagina, ct);

                foreach (var becaId in pagina)
                {
                    switch (await InactivarAsync(becaId, ventanaId, periodo, ahoraUtc, ct))
                    {
                        case true:
                            inactivadas++;
                            break;
                        case false:
                            omitidasVentana++;
                            break;
                    }
                }

                if (pagina.Count < TamanoPagina)
                {
                    break;
                }

                despuesDe = pagina[^1];
            }

            omitidas += omitidasVentana;

            if (omitidasVentana == 0 &&
                !await consultas.ExisteSolicitudPendienteAsync(programaId, periodo.Valor, ct) &&
                await CompletarAsync(ventanaId, ahoraUtc, ct))
            {
                completadas++;
            }
        }

        return new ResultadoCierreRenovacion(inactivadas, omitidas, completadas);
    }

    /// <summary>true si inactivó; false si chocó por concurrencia (se reintenta en otra corrida); null si no correspondía.</summary>
    private async Task<bool?> InactivarAsync(
        Guid becaId,
        Guid ventanaId,
        CodigoPeriodo periodo,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        var beca = await becas.ObtenerPorIdAsync(becaId, ct);
        if (beca is null)
        {
            return null;
        }

        var estadoAnterior = beca.Estado;
        var resultado = beca.InactivarPorNoRenovacion(periodo, ahoraUtc);
        if (resultado is null)
        {
            return null;
        }

        var correlationId = Guid.NewGuid();
        var registro = RegistroDecision.CrearAutomatica(
            TipoDecision.INACTIVACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ahoraUtc,
            resultado.Justificacion,
            RenovacionesComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    codigoPeriodo = periodo.Valor,
                    ventanaRenovacionId = ventanaId,
                    motivo = resultado.Motivo == MotivoInactivacionRenovacion.SinSolicitud ? "SIN_SOLICITUD" : "RENOVACION_RECHAZADA"
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaInactivadaV1(
                beca.Id, beca.PostulanteId, beca.ProgramaId, Beca.MotivoInactivacionNoRenovada, periodo.Valor),
            correlationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], ct);
            beca.LimpiarEventos();
            return true;
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            // Otra decisión simultánea (excepción, rechazo, revocación) modificó la beca; la próxima corrida la reevalúa.
            return false;
        }
    }

    private async Task<bool> CompletarAsync(Guid ventanaId, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        var ventana = await ventanas.ObtenerPorIdAsync(ventanaId, ct);
        if (ventana is null || ventana.CierreCompletadoUtc is not null)
        {
            return false;
        }

        ventana.MarcarCierreCompletado(ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarAsync([], ct);
            return true;
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            return false;
        }
    }
}

/// <summary>Registrar la excepción del programa para una beca Activa sin solicitud (HU-26.2 E5, E12).</summary>
public sealed record RegistrarExcepcionRenovacionCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? CodigoPeriodo,
    string? Justificacion,
    Guid OperationId) : IRequest<ExcepcionRenovacionDto>;

public sealed record ExcepcionRenovacionDto(
    Guid ExcepcionId,
    Guid BecaId,
    string CodigoPeriodo,
    string Justificacion,
    DateTimeOffset RegistradaUtc,
    string EstadoBeca);

/// <summary>
/// Handler delgado: autoriza al coordinador del programa de la beca, exige que exista la ventana del programa para el
/// periodo, invoca <see cref="Beca.RegistrarExcepcionRenovacion"/> y confirma el <see cref="RegistroDecision"/>
/// EXCEPCION_RENOVACION (DDD-22). No publica evento de integración: S6 la ve por <c>DecisionRegistrada.v1</c>.
/// Idempotente por <c>operationId</c>.
/// </summary>
public sealed class RegistrarExcepcionRenovacionHandler(
    IBecaRepository becas,
    IVentanaRenovacionRepository ventanas,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<RegistrarExcepcionRenovacionCommand, ExcepcionRenovacionDto>
{
    public async Task<ExcepcionRenovacionDto> Handle(RegistrarExcepcionRenovacionCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var actor = request.Actor!;

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el operationId de idempotencia.", "OPERATION_ID_INVALIDO");
        }

        var beca = await becas.ObtenerPorIdAsync(request.BecaId, cancellationToken) ?? throw RenovacionesComun.BecaNoEncontrada();
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(actor, beca.ProgramaId);

        var periodo = new CodigoPeriodo(request.CodigoPeriodo ?? string.Empty);

        if (await becas.ExisteDecisionConOperacionAsync(
                TipoDecision.EXCEPCION_RENOVACION, TipoSujeto.BECA, beca.Id, request.OperationId, cancellationToken) &&
            beca.ExcepcionesRenovacion.FirstOrDefault(e => e.Periodo == periodo) is { } previa)
        {
            return ADto(beca, previa);
        }

        _ = await ventanas.ObtenerPorProgramaYPeriodoAsync(beca.ProgramaId, periodo, cancellationToken)
            ?? throw new ExcepcionDeDominio(ConsultarVentanaRenovacionHandler.MensajeSinVentana, "VENTANA_RENOVACION_NO_ENCONTRADA");

        var ahoraUtc = reloj.AhoraUtc;
        var excepcion = beca.RegistrarExcepcionRenovacion(periodo, request.Justificacion, actor.UsuarioId, ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.EXCEPCION_RENOVACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, PoliticaAutorizacionGestionBeca.RolCoordinador),
            ahoraUtc,
            excepcion.Justificacion.Texto,
            RenovacionesComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: beca.Estado.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(new { codigoPeriodo = periodo.Valor, excepcionId = excepcion.Id }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [], cancellationToken);

        return ADto(beca, excepcion);
    }

    private static ExcepcionRenovacionDto ADto(Beca beca, ExcepcionRenovacion excepcion) =>
        new(excepcion.Id, beca.Id, excepcion.Periodo.Valor, excepcion.Justificacion.Texto, excepcion.RegistradaUtc, beca.Estado.ToString());
}

/// <summary>Becas del programa sin solicitud de renovación para el periodo de una ventana (HU-26.2 paso 6, E6, E14).</summary>
public sealed record ListarBecasSinSolicitudQuery(ActorActual? Actor, Guid VentanaId) : IRequest<BecasSinSolicitudDto>;

public sealed record BecasSinSolicitudDto(
    Guid VentanaId,
    string CodigoPeriodo,
    string EstadoVentana,
    IReadOnlyList<BecaSinSolicitudDto> Items,
    string? Mensaje);

public sealed class ListarBecasSinSolicitudHandler(
    IVentanaRenovacionRepository ventanas,
    IConsultaCierreRenovacion consultas,
    IRelojNegocio reloj) : IRequestHandler<ListarBecasSinSolicitudQuery, BecasSinSolicitudDto>
{
    public async Task<BecasSinSolicitudDto> Handle(ListarBecasSinSolicitudQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);

        var ventana = await ventanas.ObtenerPorIdAsync(request.VentanaId, cancellationToken)
            ?? throw new ExcepcionDeDominio(ConsultarVentanaRenovacionHandler.MensajeSinVentana, "VENTANA_RENOVACION_NO_ENCONTRADA");

        // HU-26.2 FA-8 / E14: solo el coordinador del programa de la ventana.
        RenovacionesComun.ExigirCoordinadorDelPrograma(request.Actor, ventana.ProgramaId);

        var items = await consultas.ListarBecasSinSolicitudAsync(ventana.ProgramaId, ventana.Periodo.Valor, cancellationToken);
        var mensaje = items.Count == 0 ? MensajesBeca.TodasSolicitaronRenovacion : null;

        return new BecasSinSolicitudDto(
            ventana.Id,
            ventana.Periodo.Valor,
            RenovacionesComun.EstadoVentana(ventana, reloj.AhoraUtc),
            items,
            mensaje);
    }
}
