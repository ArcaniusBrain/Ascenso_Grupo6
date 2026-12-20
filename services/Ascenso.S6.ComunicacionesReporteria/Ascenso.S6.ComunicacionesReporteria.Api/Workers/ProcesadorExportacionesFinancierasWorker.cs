using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Workers;

/// <summary>
/// Genera en segundo plano el archivo de exportación del estado financiero desde una instantánea inmutable
/// sin bloquear la operación diaria (RF-23, HU-23.1 Esc. 8 / FA-3).
/// </summary>
public sealed class ProcesadorExportacionesFinancierasWorker : BackgroundService
{
    private readonly ColaExportacionesFinancierasChannel _cola;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ProcesadorExportacionesFinancierasWorker> _logger;

    public ProcesadorExportacionesFinancierasWorker(
        ColaExportacionesFinancierasChannel cola,
        IServiceScopeFactory scopeFactory,
        ILogger<ProcesadorExportacionesFinancierasWorker> logger)
    {
        _cola = cola;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ReencolarPendientesAsync(stoppingToken);

        await foreach (var exportacionId in _cola.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                await mediator.Send(new GenerarExportacionEstadoFinancieroCommand(exportacionId), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "No se pudo generar la exportación financiera {ExportacionId}.", exportacionId);
            }
        }
    }

    private async Task ReencolarPendientesAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repositorio = scope.ServiceProvider.GetRequiredService<IRepositorioExportacionesFinancieras>();
            foreach (var id in await repositorio.ListarExportacionesPreparandoAsync(ct))
            {
                await _cola.EncolarAsync(id, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudieron reencolar las exportaciones financieras pendientes.");
        }
    }
}
