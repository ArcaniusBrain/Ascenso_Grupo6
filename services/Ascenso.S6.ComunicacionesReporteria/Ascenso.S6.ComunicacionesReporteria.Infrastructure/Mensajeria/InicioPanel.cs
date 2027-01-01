using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

public sealed class PanelNoDisponibleException : Exception;
public sealed class SinPanel : IConsultaPanel
{
    public Task<Panel> LeerAsync(CancellationToken ct) => throw new PanelNoDisponibleException();
}

public sealed class InicioPanel(ProyectorIndicadores panel, ILogger<InicioPanel> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await panel.ReconstruirAsync(ct); return; }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(e, "No se pudo recuperar el panel de Dirección");
                await Task.Delay(TimeSpan.FromSeconds(30), ct);
            }
        }
    }
}
