using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>
/// Validación previa de la revocación, sin código de un solo uso (HU-22.1 Escenarios 4 y 7). La interfaz solo pide
/// el desafío a S1 cuando esta validación pasa, de modo que no se envía el código si la revocación no procede.
/// </summary>
public sealed record ValidarRevocacionBecaQuery(
    ActorActual? Actor,
    Guid BecaId,
    string? Motivo,
    bool IncumplimientoGrave) : IRequest<Unit>;

public sealed class ValidarRevocacionBecaHandler(IBecaRepository repositorio)
    : IRequestHandler<ValidarRevocacionBecaQuery, Unit>
{
    public async Task<Unit> Handle(ValidarRevocacionBecaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        beca.ValidarRevocacion(request.Motivo, request.IncumplimientoGrave);
        return Unit.Value;
    }
}

/// <summary>Revocar una beca con motivo, incumplimiento grave y código de un solo uso (HU-22.1, HU-22.2).</summary>
public sealed record RevocarBecaCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? Motivo,
    bool IncumplimientoGrave,
    Guid ChallengeId,
    string? Codigo,
    Guid OperationId) : IRequest<OperacionBecaConfirmada>;

/// <summary>
/// Handler delgado (DDD_v3.3 §16.4d): autoriza, valida en el dominio, consume el código en S1, revoca y confirma en una
/// transacción la beca, el <see cref="RegistroDecision"/> REVOCACION y <c>BecaRevocada.v1</c>. La liberación del
/// presupuesto ocurre después en S2 al consumir el evento.
/// </summary>
public sealed class RevocarBecaHandler(
    IBecaRepository repositorio,
    IValidadorOtp validadorOtp,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<RevocarBecaCommand, OperacionBecaConfirmada>
{
    public const string NombreEventoIntegracion = "BecaRevocada.v1";
    public const string MensajeOperacionObligatoria = "El identificador de la operación es obligatorio.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OperacionBecaConfirmada> Handle(RevocarBecaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(MensajeOperacionObligatoria, "OPERACION_ID_OBLIGATORIO");
        }

        // Idempotencia por operationId: repetir una revocación ya confirmada devuelve el mismo resultado.
        if (beca.Estado == EstadoBeca.Revocada &&
            await repositorio.ExisteRevocacionConOperacionAsync(beca.Id, request.OperationId, cancellationToken))
        {
            return new OperacionBecaConfirmada(beca.Id, beca.Estado.ToString(), request.OperationId, beca.Version);
        }

        // Primero el dominio: si la revocación no procede, el código no se consume.
        beca.ValidarRevocacion(request.Motivo, request.IncumplimientoGrave);

        if (request.ChallengeId == Guid.Empty || string.IsNullOrWhiteSpace(request.Codigo))
        {
            throw ErroresOtp.Invalido();
        }

        var actor = request.Actor!;
        await validadorOtp.ValidarYConsumirAsync(
            actor.UsuarioId,
            TipoOperacionSensible.REVOCAR_BECA,
            beca.Id,
            request.ChallengeId,
            request.Codigo.Trim(),
            request.OperationId,
            cancellationToken);

        var ahoraUtc = reloj.AhoraUtc;
        var estadoAnterior = beca.Estado;
        var suspensionCerrada = beca.SuspensionVigente?.Id;
        var noDesembolsado = beca.Revocar(request.Motivo, request.IncumplimientoGrave, ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.REVOCACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            request.Motivo,
            GestionBecaComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    incumplimientoGrave = request.IncumplimientoGrave,
                    montoNoDesembolsado = noDesembolsado.Cantidad,
                    moneda = noDesembolsado.Moneda,
                    suspensionCerradaId = suspensionCerrada
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaRevocadaV1(
                beca.Id,
                beca.PostulanteId,
                beca.ProgramaId,
                noDesembolsado.Cantidad,
                noDesembolsado.Moneda),
            request.OperationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (ex.Codigo is "CONCURRENCIA_BECA" or "FALLO_PERSISTENCIA_DECISION")
        {
            // El código ya se consumió en S1 y no puede reutilizarse (R42): se pide uno nuevo.
            throw new ExcepcionDeDominio(MensajesBeca.RevocacionFallidaTrasCodigo, "REVOCACION_NO_CONFIRMADA");
        }

        beca.LimpiarEventos();

        return new OperacionBecaConfirmada(beca.Id, beca.Estado.ToString(), request.OperationId, beca.Version);
    }
}
