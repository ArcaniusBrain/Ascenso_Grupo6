using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Workers;

/// <summary>
/// Calcula en segundo plano el reporte consolidado institucional sin bloquear la operación diaria
/// (HU-34.1 E3, E10, FA-2). Al arrancar vuelve a encolar las solicitudes que quedaron en PREPARANDO.
/// </summary>
public sealed class ProcesadorReportesInstitucionalesWorker : BackgroundService
{
    private readonly ColaReportesInstitucionalesChannel _cola;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ProcesadorReportesInstitucionalesWorker> _logger;

    public ProcesadorReportesInstitucionalesWorker(
        ColaReportesInstitucionalesChannel cola,
        IServiceScopeFactory scopeFactory,
        ILogger<ProcesadorReportesInstitucionalesWorker> logger)
    {
        _cola = cola;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ReencolarPendientesAsync(stoppingToken);

        await foreach (var solicitudId in _cola.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                await mediator.Send(new GenerarReporteInstitucionalCommand(solicitudId), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "No se pudo generar el reporte institucional {SolicitudId}.", solicitudId);
            }
        }
    }

    private async Task ReencolarPendientesAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repositorio = scope.ServiceProvider.GetRequiredService<IRepositorioSolicitudesInstitucionales>();
            foreach (var id in await repositorio.ListarPreparandoAsync(ct))
            {
                await _cola.EncolarAsync(id, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudieron reencolar los reportes institucionales pendientes.");
        }
    }
}
