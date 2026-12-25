using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Presupuesto;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ascenso.S2.CatalogoFondos.Infrastructure.Mensajeria;

public enum ResultadoConsumoEventoS2
{
    PROCESADO = 1,
    DUPLICADO_OMITIDO = 2,
    EVENTO_NO_RELEVANTE = 3
}

/// <summary>
/// Consumidor idempotente de eventos de integración en S2 sobre <see cref="PresupuestoPrograma"/> (ADR-13, ADR-25, RF-12, RF-26).
/// Confirma la mutación del agregado, cualquier evento Outbox (<c>CupoLiberado.v1</c>) y la marca <see cref="InboxMessage"/>
/// en una sola transacción EF Core con reintento ante concurrencia optimista.
/// </summary>
public sealed class ProcesadorEventosPresupuesto(
    CatalogoFondosDbContext db,
    IProgramaRepository programaRepo,
    IPresupuestoProgramaRepository presupuestoRepo,
    IEscritorOutboxCatalogo outbox,
    IEjecutorConcurrenciaPresupuesto ejecutor,
    IRelojNegocio reloj,
    ILogger<ProcesadorEventosPresupuesto> logger)
{
    public const string NombreConsumidor = "s2.presupuesto-eventos";

    public const string EventoOfertaAceptada = "OfertaAceptada.v1";
    public const string EventoOfertaRechazada = "OfertaRechazada.v1";
    public const string EventoOfertaExpirada = "OfertaExpirada.v1";
    public const string EventoBecaRevocada = "BecaRevocada.v1";
    public const string EventoPagoConfirmado = "PagoConfirmado.v1";
    public const string EventoCicloPublicado = "CicloPublicado.v1";
    public const string EventoRenovacionSolicitada = "RenovacionSolicitada.v1";
    public const string EventoRenovacionAprobada = "RenovacionAprobada.v1";
    public const string EventoRenovacionRechazada = "RenovacionRechazada.v1";

    public static readonly string[] RoutingKeysSoportadas =
    [
        EventoOfertaAceptada,
        EventoOfertaRechazada,
        EventoOfertaExpirada,
        EventoBecaRevocada,
        EventoPagoConfirmado,
        EventoCicloPublicado,
        EventoRenovacionSolicitada,
        EventoRenovacionAprobada,
        EventoRenovacionRechazada
    ];

    private static readonly HashSet<string> SetEventosSoportados = new(RoutingKeysSoportadas, StringComparer.Ordinal);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static bool EsRelevante(string? eventType) =>
        !string.IsNullOrWhiteSpace(eventType) && SetEventosSoportados.Contains(eventType.Trim());

    public Task<ResultadoConsumoEventoS2> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        var tipo = (eventType ?? string.Empty).Trim();
        if (!EsRelevante(tipo))
        {
            return Task.FromResult(ResultadoConsumoEventoS2.EVENTO_NO_RELEVANTE);
        }

        return ejecutor.EjecutarConReintentoAsync(async token =>
        {
            var yaProcesado = await db.InboxMessages
                .AsNoTracking()
                .AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, token);

            if (yaProcesado)
            {
                return ResultadoConsumoEventoS2.DUPLICADO_OMITIDO;
            }

            var ahoraUtc = reloj.AhoraUtc;

            switch (tipo)
            {
                case EventoOfertaAceptada:
                    await ProcesarOfertaAceptadaAsync(Deserializar<OfertaAceptadaV1>(payloadJson), ahoraUtc, token);
                    break;

                case EventoOfertaRechazada:
                    await ProcesarLiberacionOfertaAsync(
                        Deserializar<OfertaRechazadaV1>(payloadJson).ReservaId,
                        MotivoLiberacionReserva.RECHAZO,
                        eventId,
                        ahoraUtc,
                        token);
                    break;

                case EventoOfertaExpirada:
                    await ProcesarLiberacionOfertaAsync(
                        Deserializar<OfertaExpiradaV1>(payloadJson).ReservaId,
                        MotivoLiberacionReserva.EXPIRACION,
                        eventId,
                        ahoraUtc,
                        token);
                    break;

                case EventoBecaRevocada:
                    await ProcesarBecaRevocadaAsync(Deserializar<BecaRevocadaV1>(payloadJson), eventId, ahoraUtc, token);
                    break;

                case EventoPagoConfirmado:
                    await ProcesarPagoConfirmadoAsync(Deserializar<PagoConfirmadoV1>(payloadJson), ahoraUtc, token);
                    break;

                case EventoCicloPublicado:
                    await ProcesarCicloPublicadoAsync(Deserializar<CicloPublicadoV1>(payloadJson), ahoraUtc, token);
                    break;

                case EventoRenovacionSolicitada:
                    await ProcesarRenovacionSolicitadaAsync(Deserializar<RenovacionSolicitadaV1>(payloadJson), ahoraUtc, token);
                    break;

                case EventoRenovacionAprobada:
                    await ProcesarRenovacionAprobadaAsync(Deserializar<RenovacionAprobadaV1>(payloadJson), ahoraUtc, token);
                    break;

                case EventoRenovacionRechazada:
                    await ProcesarRenovacionRechazadaAsync(Deserializar<RenovacionRechazadaV1>(payloadJson), eventId, ahoraUtc, token);
                    break;
            }

            await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, ahoraUtc), token);
            await db.SaveChangesAsync(token);
            return ResultadoConsumoEventoS2.PROCESADO;
        }, ct);
    }

    private async Task ProcesarOfertaAceptadaAsync(OfertaAceptadaV1 ev, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        if (ev.ReservaId == Guid.Empty)
        {
            return;
        }

        var presupuesto = await presupuestoRepo.ObtenerPorReservaIdAsync(ev.ReservaId, ct);
        if (presupuesto is null)
        {
            logger.LogWarning("S2 omitió OfertaAceptada.v1: reserva {ReservaId} no existe.", ev.ReservaId);
            return;
        }

        presupuesto.ConfirmarOtorgamiento(ev.ReservaId, ahoraUtc);
    }

    private async Task ProcesarLiberacionOfertaAsync(
        Guid reservaId,
        MotivoLiberacionReserva motivo,
        Guid causationId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        if (reservaId == Guid.Empty)
        {
            return;
        }

        var presupuesto = await presupuestoRepo.ObtenerPorReservaIdAsync(reservaId, ct);
        if (presupuesto is null)
        {
            logger.LogWarning("S2 omitió liberación ({Motivo}): reserva {ReservaId} no existe.", motivo, reservaId);
            return;
        }

        var resultado = presupuesto.LiberarReserva(reservaId, motivo, ahoraUtc);
        if (!resultado.YaEstabaLiberada && resultado.SeLiberoCupo)
        {
            await PublicarCupoLiberadoAsync(
                presupuesto.ProgramaId,
                resultado.Reserva.CicloId,
                resultado.Reserva.Id,
                motivo,
                resultado.MontoLiberado,
                presupuesto.Moneda,
                causationId,
                ahoraUtc,
                ct);
        }
    }

    private async Task ProcesarBecaRevocadaAsync(
        BecaRevocadaV1 ev,
        Guid causationId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        var presupuesto = await presupuestoRepo.ObtenerPorProgramaIdAsync(ev.ProgramaId, ct);
        if (presupuesto is null)
        {
            logger.LogWarning("S2 omitió BecaRevocada.v1: presupuesto del programa {ProgramaId} no existe.", ev.ProgramaId);
            return;
        }

        var moneda = string.IsNullOrWhiteSpace(ev.Moneda) ? presupuesto.Moneda : ev.Moneda;
        var monto = new Dinero(Math.Max(0m, ev.MontoNoDesembolsado), moneda);
        var montoAplicado = Math.Min(monto.Cantidad, presupuesto.Otorgado);

        presupuesto.LiberarBecaRevocada(monto, cicloId: null, referenciaId: ev.BecaId, ahoraUtc);

        await PublicarCupoLiberadoAsync(
            presupuesto.ProgramaId,
            cicloId: null,
            referenciaId: ev.BecaId,
            MotivoLiberacionReserva.REVOCACION,
            montoAplicado,
            presupuesto.Moneda,
            causationId,
            ahoraUtc,
            ct);
    }

    private async Task ProcesarPagoConfirmadoAsync(PagoConfirmadoV1 ev, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        var presupuesto = await presupuestoRepo.ObtenerPorProgramaIdAsync(ev.ProgramaId, ct);
        if (presupuesto is null)
        {
            logger.LogWarning("S2 omitió PagoConfirmado.v1: presupuesto del programa {ProgramaId} no existe.", ev.ProgramaId);
            return;
        }

        var moneda = string.IsNullOrWhiteSpace(ev.Moneda) ? presupuesto.Moneda : ev.Moneda;
        presupuesto.RegistrarDesembolso(new Dinero(ev.Monto, moneda), ahoraUtc);
    }

    private async Task ProcesarCicloPublicadoAsync(CicloPublicadoV1 ev, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        if (ev.ProgramaId == Guid.Empty || ev.CicloId == Guid.Empty || ev.CupoNuevos <= 0)
        {
            return;
        }

        var presupuesto = await presupuestoRepo.ObtenerPorProgramaIdAsync(ev.ProgramaId, ct);
        if (presupuesto is null)
        {
            var programa = await programaRepo.ObtenerPorIdAsync(ev.ProgramaId, ct);
            if (programa is null)
            {
                logger.LogWarning("S2 omitió CicloPublicado.v1: programa {ProgramaId} no existe.", ev.ProgramaId);
                return;
            }

            presupuesto = PresupuestoPrograma.Crear(
                programa.Id,
                programa.CupoBecarios,
                programa.MontoPorPeriodo.Moneda,
                ahoraUtc);
            await presupuestoRepo.AgregarAsync(presupuesto, ct);
        }

        presupuesto.RegistrarCupoCiclo(ev.CicloId, ev.CupoNuevos, ahoraUtc);
    }

    private async Task ProcesarRenovacionSolicitadaAsync(
        RenovacionSolicitadaV1 ev,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        // R32: solo hay reserva adicional en S2 cuando la renovación excede la duración original de la beca.
        if (ev.ReservaId is not { } reservaId || reservaId == Guid.Empty)
        {
            return;
        }

        var presupuesto = await presupuestoRepo.ObtenerPorReservaIdAsync(reservaId, ct);
        if (presupuesto is null)
        {
            logger.LogWarning("S2 omitió RenovacionSolicitada.v1: reserva {ReservaId} no existe.", reservaId);
            return;
        }

        presupuesto.VincularReserva(reservaId, ev.SolicitudRenovacionId, ahoraUtc);
    }

    private async Task ProcesarRenovacionAprobadaAsync(
        RenovacionAprobadaV1 ev,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        if (ev.ReservaId is not { } reservaId || reservaId == Guid.Empty)
        {
            return;
        }

        var presupuesto = await presupuestoRepo.ObtenerPorReservaIdAsync(reservaId, ct);
        if (presupuesto is null)
        {
            logger.LogWarning("S2 omitió RenovacionAprobada.v1: reserva {ReservaId} no existe.", reservaId);
            return;
        }

        presupuesto.ConfirmarRenovacion(reservaId, ahoraUtc);
    }

    private async Task ProcesarRenovacionRechazadaAsync(
        RenovacionRechazadaV1 ev,
        Guid causationId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        if (ev.ReservaId is not { } reservaId || reservaId == Guid.Empty)
        {
            return;
        }

        await ProcesarLiberacionOfertaAsync(
            reservaId,
            MotivoLiberacionReserva.RECHAZO,
            causationId,
            ahoraUtc,
            ct);
    }

    private Task PublicarCupoLiberadoAsync(
        Guid programaId,
        Guid? cicloId,
        Guid referenciaId,
        MotivoLiberacionReserva motivo,
        decimal montoLiberado,
        string moneda,
        Guid causationId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        var evento = new CupoLiberadoV1(
            programaId,
            cicloId,
            referenciaId,
            motivo.ToString(),
            montoLiberado,
            moneda,
            ahoraUtc);

        return outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            LiberarReservaInternaHandler.NombreEventoCupoLiberado,
            schemaVersion: 1,
            evento,
            correlationId: Guid.NewGuid(),
            causationId: causationId,
            occurredAtUtc: ahoraUtc,
            ct: ct);
    }

    internal static T Deserializar<T>(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        var cuerpo = raiz.ValueKind == JsonValueKind.Object
                     && raiz.TryGetProperty("payload", out var payload)
                     && payload.ValueKind == JsonValueKind.Object
            ? payload
            : raiz;

        return cuerpo.Deserialize<T>(JsonOptions)
               ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
    }
}
