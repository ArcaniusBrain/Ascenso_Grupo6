using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Consecuencias;

/// <summary>
/// Validación previa de la consecuencia, sin código de un solo uso (molde de <see cref="ValidarRevocacionBecaQuery"/>).
/// La interfaz solo pide el desafío <c>APLICAR_CONSECUENCIA_REVOCATORIA</c> a S1 cuando esta validación pasa.
/// </summary>
public sealed record ValidarConsecuenciaQuery(
    ActorActual? Actor,
    Guid BecaId,
    Guid EvaluacionCumplimientoId,
    string? Consecuencia,
    string? SiguientePaso,
    string? Justificacion,
    DateOnly? FechaRevision) : IRequest<Unit>;

public sealed class ValidarConsecuenciaHandler(
    IBecaRepository repositorio,
    IConsultaCasosIncumplimiento casos,
    IConsultaPoliticasConsecuencias politicas) : IRequestHandler<ValidarConsecuenciaQuery, Unit>
{
    public async Task<Unit> Handle(ValidarConsecuenciaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        var tipo = ConsecuenciasComun.Parsear(request.Consecuencia);
        var caso = await ConsecuenciasComun.CargarCasoAsync(casos, beca.Id, request.EvaluacionCumplimientoId, cancellationToken);
        var contempladas = await ConsecuenciasComun.CargarContempladasAsync(politicas, beca.ProgramaId, cancellationToken);

        beca.ValidarConsecuenciaPermanencia(
            caso,
            tipo,
            request.SiguientePaso,
            request.Justificacion,
            contempladas,
            request.FechaRevision,
            indefinida: tipo == Consecuencia.SUSPENSION && request.FechaRevision is null);

        return Unit.Value;
    }
}

/// <summary>
/// Aplicar la consecuencia por incumplimiento de permanencia (HU-25.2; <c>AplicarConsecuenciaCommand</c> de
/// <c>contracts/openapi.yaml</c>). <c>FechaRevision</c> nula en una suspensión la deja indefinida (HU-21.1). El código
/// de un solo uso solo se exige para la revocación (operación <c>APLICAR_CONSECUENCIA_REVOCATORIA</c>).
/// </summary>
public sealed record AplicarConsecuenciaCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid EvaluacionCumplimientoId,
    string? Consecuencia,
    string? SiguientePaso,
    string? Justificacion,
    DateOnly? FechaRevision,
    Guid ChallengeId,
    string? Codigo,
    Guid OperationId) : IRequest<ConsecuenciaAplicadaDto>;

/// <summary>
/// Handler delgado (design.md §5): autoriza, carga la beca, el caso y la política vigente, resuelve la idempotencia por
/// <c>operationId</c>, valida el dominio sin cambiarlo, consume el código solo si es una revocación, aplica y confirma
/// en una transacción la beca, el <see cref="RegistroDecision"/> CONSECUENCIA_APLICADA, <c>BecaSuspendida.v1</c> o
/// <c>BecaRevocada.v1</c> si cambia el estado, y <c>ConsecuenciaPermanenciaAplicada.v1</c>.
/// </summary>
public sealed class AplicarConsecuenciaHandler(
    IBecaRepository repositorio,
    IConsultaCasosIncumplimiento casos,
    IConsultaPoliticasConsecuencias politicas,
    IValidadorOtp validadorOtp,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<AplicarConsecuenciaCommand, ConsecuenciaAplicadaDto>
{
    public const string NombreEventoIntegracion = "ConsecuenciaPermanenciaAplicada.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ConsecuenciaAplicadaDto> Handle(AplicarConsecuenciaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(RevocarBecaHandler.MensajeOperacionObligatoria, "OPERACION_ID_OBLIGATORIO");
        }

        // Idempotencia por operationId: repetir una consecuencia ya confirmada devuelve el mismo resultado.
        if (await repositorio.ExisteDecisionConOperacionAsync(
                TipoDecision.CONSECUENCIA_APLICADA, TipoSujeto.BECA, beca.Id, request.OperationId, cancellationToken) &&
            beca.ConsecuenciasPermanencia.FirstOrDefault(c => c.EvaluacionCumplimientoId == request.EvaluacionCumplimientoId)
                is { } yaAplicada)
        {
            return new ConsecuenciaAplicadaDto(
                beca.Id, beca.Estado.ToString(), yaAplicada.Tipo.ToString(), request.OperationId, beca.Version);
        }

        var tipo = ConsecuenciasComun.Parsear(request.Consecuencia);
        var caso = await ConsecuenciasComun.CargarCasoAsync(casos, beca.Id, request.EvaluacionCumplimientoId, cancellationToken);
        var contempladas = await ConsecuenciasComun.CargarContempladasAsync(politicas, beca.ProgramaId, cancellationToken);
        var indefinida = tipo == Consecuencia.SUSPENSION && request.FechaRevision is null;

        // Primero el dominio: si la consecuencia no procede, el código no se consume.
        beca.ValidarConsecuenciaPermanencia(
            caso, tipo, request.SiguientePaso, request.Justificacion, contempladas, request.FechaRevision, indefinida);

        var actor = request.Actor!;
        var exigeCodigo = tipo == Consecuencia.REVOCACION;
        if (exigeCodigo)
        {
            if (request.ChallengeId == Guid.Empty || string.IsNullOrWhiteSpace(request.Codigo))
            {
                throw ErroresOtp.Invalido();
            }

            await validadorOtp.ValidarYConsumirAsync(
                actor.UsuarioId,
                TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA,
                beca.Id,
                request.ChallengeId,
                request.Codigo.Trim(),
                request.OperationId,
                cancellationToken);
        }

        var ahoraUtc = reloj.AhoraUtc;
        var estadoAnterior = beca.Estado;
        var resultado = beca.AplicarConsecuenciaPermanencia(
            caso,
            tipo,
            request.SiguientePaso,
            request.Justificacion,
            contempladas,
            request.FechaRevision,
            indefinida,
            actor.UsuarioId,
            ahoraUtc);
        var consecuencia = resultado.Consecuencia;

        var registro = RegistroDecision.Crear(
            TipoDecision.CONSECUENCIA_APLICADA,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            consecuencia.Justificacion.Texto,
            GestionBecaComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    evaluacionCumplimientoId = consecuencia.EvaluacionCumplimientoId,
                    tipo = consecuencia.Tipo.ToString(),
                    codigoPeriodo = consecuencia.CodigoPeriodo.Valor,
                    condicionesIncumplidas = consecuencia.CondicionesIncumplidas,
                    siguientePaso = consecuencia.SiguientePaso
                },
                JsonOptions));

        var eventos = new List<EventoIntegracionSaliente>();

        if (resultado.Suspension is { } suspension)
        {
            eventos.Add(new EventoIntegracionSaliente(
                SuspenderBecaHandler.NombreEventoIntegracion,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new BecaSuspendidaV1(
                    beca.Id,
                    beca.PostulanteId,
                    beca.ProgramaId,
                    GestionBecaComun.NombreTipo(suspension.Tipo),
                    suspension.FechaRevision,
                    suspension.Motivo.Texto,
                    suspension.AccionRequerida),
                request.OperationId,
                ahoraUtc));
        }

        if (resultado.MontoNoDesembolsado is { } noDesembolsado)
        {
            eventos.Add(new EventoIntegracionSaliente(
                RevocarBecaHandler.NombreEventoIntegracion,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new BecaRevocadaV1(
                    beca.Id,
                    beca.PostulanteId,
                    beca.ProgramaId,
                    noDesembolsado.Cantidad,
                    noDesembolsado.Moneda),
                request.OperationId,
                ahoraUtc));
        }

        eventos.Add(new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new ConsecuenciaPermanenciaAplicadaV1(
                consecuencia.EvaluacionCumplimientoId,
                beca.Id,
                consecuencia.CodigoPeriodo.Valor,
                consecuencia.CondicionesIncumplidas,
                consecuencia.Tipo.ToString(),
                consecuencia.SiguientePaso,
                consecuencia.AplicadaUtc),
            request.OperationId,
            ahoraUtc));

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, eventos, cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (exigeCodigo && ex.Codigo is "CONCURRENCIA_BECA" or "FALLO_PERSISTENCIA_DECISION")
        {
            // El código ya se consumió en S1 y no puede reutilizarse (R42): se pide uno nuevo.
            throw new ExcepcionDeDominio(MensajesBeca.RevocacionFallidaTrasCodigo, "REVOCACION_NO_CONFIRMADA");
        }

        beca.LimpiarEventos();

        return new ConsecuenciaAplicadaDto(
            beca.Id, beca.Estado.ToString(), consecuencia.Tipo.ToString(), request.OperationId, beca.Version);
    }
}
