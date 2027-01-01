using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

public sealed record PresupuestoPanel(string ProgramaId, string? Moneda, decimal? Ejecutado, decimal? Disponible, string Estado);
public sealed record CicloPanel(string CicloId, string ProgramaId, string CodigoPeriodo, DateOnly Apertura, DateOnly Cierre);
public sealed record IndicadorPanel(string Estado, decimal? Valor = null);
public sealed record ValoresPanel(IndicadorPanel PostulantesActivos, IndicadorPanel TasaAprobacion,
    IReadOnlyList<PresupuestoPanel> Presupuestos, IndicadorPanel BecariosEnRiesgo);
public sealed record Panel(DateTime? ActualizadoEnUtc, DateTime ConsultadoEnUtc, IReadOnlyList<CicloPanel> Ciclos, ValoresPanel Indicadores);

public interface IConsultaPanel
{
    Task<Panel> LeerAsync(CancellationToken ct);
}

public interface IAvisoPanel
{
    Task ActualizarAsync(CancellationToken ct);
}

public sealed record ConsultarIndicadores : IRequest<Panel>;
public sealed class ConsultarIndicadoresHandler(IConsultaPanel panel) : IRequestHandler<ConsultarIndicadores, Panel>
{
    public Task<Panel> Handle(ConsultarIndicadores request, CancellationToken ct) => panel.LeerAsync(ct);
}

// HU-40.1. Las tres fórmulas requieren definición de Dirección. No inferirlas de conteos de eventos.
public static class PoliticaPanel
{
    public static Panel Crear(DateTime? ultima, DateTime ahora, IEnumerable<CicloPanel> ciclos,
        IReadOnlyList<PresupuestoPanel> fondos)
    {
        var hoy = DateOnly.FromDateTime(ahora.AddHours(-4));
        var abiertos = ciclos.Where(c => c.Apertura <= hoy && hoy <= c.Cierre).OrderBy(c => c.CicloId).ToArray();
        var pendiente = new IndicadorPanel("DEFINICION_PENDIENTE");
        return new(ultima, ahora, abiertos, new(abiertos.Length == 0 ? new("SIN_CICLOS") : pendiente,
            pendiente, fondos, pendiente));
    }

    public static PresupuestoPanel Resumir(DatosEstadoFinanciero datos)
    {
        var id = datos.ProgramaId.ToString();
        try
        {
            var resumen = CalculadoraEstadoFinanciero.Calcular(datos);
            if (datos.Aportes.Count == 0)
                return datos.Pagos.Any(p => p.Confirmado)
                    ? new(id, resumen.Moneda, resumen.Desembolsado, null, "SIN_APORTES")
                    : new(id, null, null, null, "SIN_DATOS");
            return new(id, resumen.Moneda, resumen.Desembolsado,
                resumen.Comprometido + resumen.Desembolsado > resumen.PresupuestoTotal ? null : resumen.Disponible,
                resumen.Comprometido + resumen.Desembolsado > resumen.PresupuestoTotal ? "INCOMPLETO" : "DISPONIBLE");
        }
        catch (ExcepcionDeDominio)
        {
            return new(id, null, null, null, "INCOMPLETO");
        }
    }
}
