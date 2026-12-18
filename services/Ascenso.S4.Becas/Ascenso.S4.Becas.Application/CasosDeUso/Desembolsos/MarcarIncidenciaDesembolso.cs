using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>
/// Marca un desembolso confirmado como Fallido o Devuelto, conservando autor y fecha originales (HU-20.2).
/// </summary>
public sealed record MarcarIncidenciaDesembolsoCommand(
    ActorActual? Actor,
    Guid DesembolsoId,
    string? Tipo,
    Guid OperationId) : IRequest<IncidenciaRegistradaRespuesta>;

public sealed class MarcarIncidenciaDesembolsoHandler(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
    : IRequestHandler<MarcarIncidenciaDesembolsoCommand, IncidenciaRegistradaRespuesta>
{
    public const string NombreEventoFallido = "PagoFallido.v1";
    public const string NombreEventoDevuelto = "PagoDevuelto.v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IncidenciaRegistradaRespuesta> Handle(
        MarcarIncidenciaDesembolsoCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);

        var beca = await repositorio.ObtenerPorDesembolsoIdAsync(request.DesembolsoId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El desembolso indicado no existe.", "DESEMBOLSO_NO_ENCONTRADO");

        PoliticaAutorizacionCalendarioDesembolsos.ExigirFinanzasParaEditar(request.Actor, beca.ProgramaId);

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(RevocarBecaHandler.MensajeOperacionObligatoria, "OPERATION_ID_INVALIDO");
        }

        var tipoIncidencia = ParsearTipoIncidencia(request.Tipo);
        if (!tipoIncidencia.HasValue)
        {
            throw new ExcepcionDeDominio(MensajesBeca.TipoIncidenciaObligatorio, "TIPO_INCIDENCIA_OBLIGATORIO");
        }

        var tipoDecision = tipoIncidencia.Value == TipoIncidenciaPago.Fallido
            ? TipoDecision.PAGO_FALLIDO
            : TipoDecision.PAGO_DEVUELTO;

        if (await repositorio.ExisteDecisionConOperacionAsync(
                tipoDecision,
                TipoSujeto.BECA,
                beca.Id,
                request.OperationId,
                cancellationToken))
        {
            var pagoExistente = beca.Desembolsos
                .FirstOrDefault(d => d.Id == request.DesembolsoId)?
                .Pagos.LastOrDefault(p => p.TipoIncidencia.HasValue);

            if (pagoExistente is not null)
            {
                return new IncidenciaRegistradaRespuesta(
                    request.DesembolsoId,
                    pagoExistente.TipoIncidencia!.Value.ToString().ToUpperInvariant(),
                    request.OperationId,
                    pagoExistente.IncidenciaRegistradaPorNombre,
                    pagoExistente.IncidenciaRegistradaEnUtc,
                    beca.Version);
            }
        }

        var actor = request.Actor!;
        var actorNombre = DestinatarioPagoHelper.NombreActor(actor);
        var ahoraUtc = reloj.AhoraUtc;

        var pagoMarcado = beca.MarcarIncidenciaDesembolso(
            request.DesembolsoId,
            tipoIncidencia,
            actor.UsuarioId,
            actorNombre,
            ahoraUtc);

        var estadoTexto = tipoIncidencia.Value.ToString().ToUpperInvariant();
        var periodoDesembolso = beca.Desembolsos.FirstOrDefault(d => d.Id == request.DesembolsoId)?.Periodo.Valor;
        var registro = RegistroDecision.Crear(
            tipoDecision,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            $"Desembolso {request.DesembolsoId} marcado como {tipoIncidencia.Value.ToString().ToLowerInvariant()}",
            GestionBecaComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: EstadoPago.Confirmado.ToString(),
            estadoNuevo: pagoMarcado.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    desembolsoId = request.DesembolsoId,
                    pagoId = pagoMarcado.Id,
                    tipoIncidencia = estadoTexto,
                    autorNombre = pagoMarcado.IncidenciaRegistradaPorNombre,
                    fechaIncidenciaUtc = pagoMarcado.IncidenciaRegistradaEnUtc
                },
                JsonOptions));

        EventoIntegracionSaliente evento = tipoIncidencia.Value == TipoIncidenciaPago.Fallido
            ? new EventoIntegracionSaliente(
                NombreEventoFallido,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new PagoFallidoV1(beca.Id, request.DesembolsoId, pagoMarcado.Id, "Marcado como fallido", periodoDesembolso),
                request.OperationId,
                ahoraUtc)
            : new EventoIntegracionSaliente(
                NombreEventoDevuelto,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new PagoDevueltoV1(beca.Id, request.DesembolsoId, pagoMarcado.Id, "Marcado como devuelto", periodoDesembolso),
                request.OperationId,
                ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ConflictoConcurrenciaCalendario, "CONCURRENCIA_BECA");
        }

        beca.LimpiarEventos();

        return new IncidenciaRegistradaRespuesta(
            request.DesembolsoId,
            estadoTexto,
            request.OperationId,
            pagoMarcado.IncidenciaRegistradaPorNombre,
            pagoMarcado.IncidenciaRegistradaEnUtc,
            beca.Version);
    }

    private static TipoIncidenciaPago? ParsearTipoIncidencia(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        if (string.Equals(valor.Trim(), "FALLIDO", StringComparison.OrdinalIgnoreCase))
        {
            return TipoIncidenciaPago.Fallido;
        }

        if (string.Equals(valor.Trim(), "DEVUELTO", StringComparison.OrdinalIgnoreCase))
        {
            return TipoIncidenciaPago.Devuelto;
        }

        return null;
    }
}
