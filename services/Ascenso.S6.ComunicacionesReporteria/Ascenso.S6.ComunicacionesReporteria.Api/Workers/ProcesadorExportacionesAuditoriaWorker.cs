using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Workers;

/// <summary>
/// Genera en segundo plano el archivo de exportación de auditoría sin bloquear la operación diaria
/// (RF-36, HU-36.1 Esc. 3 y 9 / FA-5 y FA-6).
/// </summary>
public sealed class ProcesadorExportacionesAuditoriaWorker : BackgroundService
{
    private readonly ColaExportacionesAuditoriaChannel _cola;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ProcesadorExportacionesAuditoriaWorker> _logger;

    public ProcesadorExportacionesAuditoriaWorker(
        ColaExportacionesAuditoriaChannel cola,
        IServiceScopeFactory scopeFactory,
        ILogger<ProcesadorExportacionesAuditoriaWorker> logger)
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
                await mediator.Send(new GenerarExportacionAuditoriaCommand(exportacionId), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "No se pudo generar la exportación de auditoría {ExportacionId}.", exportacionId);
            }
        }
    }

    private async Task ReencolarPendientesAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repositorio = scope.ServiceProvider.GetRequiredService<IRepositorioExportacionesAuditoria>();
            foreach (var id in await repositorio.ListarExportacionesPreparandoAsync(ct))
            {
                await _cola.EncolarAsync(id, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudieron reencolar las exportaciones de auditoría pendientes.");
        }
    }
}
