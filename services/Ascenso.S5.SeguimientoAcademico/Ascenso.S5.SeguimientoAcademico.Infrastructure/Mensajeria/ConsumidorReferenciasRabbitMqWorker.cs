using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;

/// <summary>Actualiza las referencias locales de seguimiento con los eventos de S2 y S4 (design.md §4 de RF-24).</summary>
public sealed class ConsumidorReferenciasRabbitMqWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> options,
    ILogger<ConsumidorReferenciasRabbitMqWorker> logger)
    : ConsumidorRabbitMqS5(NombreCola, RoutingKeys, scopeFactory, options, logger)
{
    public const string NombreCola = "s5.referencias-seguimiento";

    private static readonly string[] RoutingKeys =
    [
        ProyectorReferenciasSeguimiento.EventoBecaActivada,
        ProyectorReferenciasSeguimiento.EventoPeriodoMarcadoActual,
        ProyectorReferenciasSeguimiento.EventoPeriodoAbierto,
        ProyectorReferenciasSeguimiento.EventoConvenioUniversidad,
        ProyectorReferenciasSeguimiento.EventoCondicionesPermanencia,
        ProyectorReferenciasSeguimiento.EventoConsecuenciaAplicada
    ];

    protected override Task<ResultadoConsumoEvento> ProcesarAsync(
        IServiceProvider servicios,
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct) =>
        servicios.GetRequiredService<ProyectorReferenciasSeguimiento>().ProcesarEventoAsync(eventId, eventType, payloadJson, ct);
}

/// <summary>
/// Procesa en segundo plano los envíos por API (HU-24.3). Tiene su propia cola para que un lote grande no retrase las
/// referencias.
/// </summary>
public sealed class ConsumidorLotesRabbitMqWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> options,
    ILogger<ConsumidorLotesRabbitMqWorker> logger)
    : ConsumidorRabbitMqS5(ProcesadorLotesAcademicos.NombreConsumidor, RoutingKeys, scopeFactory, options, logger)
{
    private static readonly string[] RoutingKeys = [RecibirLoteReportesHandler.NombreEvento];

    protected override Task<ResultadoConsumoEvento> ProcesarAsync(
        IServiceProvider servicios,
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct) =>
        servicios.GetRequiredService<ProcesadorLotesAcademicos>().ProcesarEventoAsync(eventId, eventType, payloadJson, ct);
}
