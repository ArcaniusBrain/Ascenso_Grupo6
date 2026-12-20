using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;

/// <summary>
/// Servicio de dominio puro que calcula el estado financiero agregado de un programa (RF-23, HU-23.1,
/// design D4). Consistente con <c>PresupuestoPrograma</c> en S2 y sin mezclar monedas ni exponer datos individuales.
/// </summary>
public static class CalculadoraEstadoFinanciero
{
    public const string MonedaPorDefecto = "USD";

    public static ResultadoEstadoFinanciero Calcular(DatosEstadoFinanciero datos)
    {
        if (datos.ProgramaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica un programa válido.", "PROGRAMA_ID_INVALIDO");
        }

        var moneda = ResolverMoneda(datos);
        var presupuestoTotal = datos.Aportes.Sum(a => a.Monto);
        var desembolsado = datos.Pagos.Where(p => p.CuentaComoDesembolsado).Sum(p => p.Monto);

        var ofertasPendientes = datos.Ofertas
            .Where(o => o.Estado == EstadoOfertaFinanciera.PENDIENTE)
            .Sum(o => o.MontoTotalReservado);

        // Solo las renovaciones que exceden la duración original reservan presupuesto adicional (R31/A1 vs R32/A2).
        var renovacionesPendientes = datos.Renovaciones
            .Where(r => r.Estado == EstadoRenovacionFinanciera.PENDIENTE && r.ExcedeDuracionOriginal)
            .Sum(r => r.Monto);

        var otorgadoBruto =
            datos.Ofertas
                .Where(o => o.Estado == EstadoOfertaFinanciera.ACEPTADA)
                .Sum(o => o.MontoTotalAceptado ?? o.MontoTotalReservado)
            + datos.Renovaciones
                .Where(r => r.Estado == EstadoRenovacionFinanciera.APROBADA && r.ExcedeDuracionOriginal)
                .Sum(r => r.Monto);

        // Solo una beca Revocada libera lo no desembolsado; Suspendida e Inactiva conservan el comprometido (C3, R27).
        var revocadoNoDesembolsado = datos.Becas
            .Where(b => b.EstadoVigente() == EstadoBecaFinanciera.Revocada)
            .Sum(b => b.MontoNoDesembolsadoRevocado ?? 0m);

        var otorgadoNeto = Math.Max(0m, otorgadoBruto - revocadoNoDesembolsado);
        var comprometidoBecas = Math.Max(0m, otorgadoNeto - desembolsado);
        var comprometido = comprometidoBecas + ofertasPendientes + renovacionesPendientes;
        var disponible = Math.Max(0m, presupuestoTotal - comprometido - desembolsado);

        int activas = 0, suspendidas = 0, inactivas = 0, revocadas = 0;
        foreach (var beca in datos.Becas)
        {
            switch (beca.EstadoVigente())
            {
                case EstadoBecaFinanciera.Activa:
                    activas++;
                    break;
                case EstadoBecaFinanciera.Suspendida:
                    suspendidas++;
                    break;
                case EstadoBecaFinanciera.Inactiva:
                    inactivas++;
                    break;
                case EstadoBecaFinanciera.Revocada:
                    revocadas++;
                    break;
            }
        }

        var desglose = new DesgloseBecasEstado(
            activas,
            suspendidas,
            inactivas,
            revocadas,
            datos.Ofertas.Count(o => o.Estado == EstadoOfertaFinanciera.PENDIENTE),
            datos.Renovaciones.Count(r => r.Estado == EstadoRenovacionFinanciera.PENDIENTE));

        var sinMovimientos = datos.Ofertas.Count == 0
                             && datos.Becas.Count == 0
                             && datos.Renovaciones.Count == 0
                             && datos.Pagos.Count == 0;

        return new ResultadoEstadoFinanciero(
            datos.ProgramaId,
            moneda,
            presupuestoTotal,
            comprometido,
            comprometidoBecas,
            ofertasPendientes,
            renovacionesPendientes,
            desembolsado,
            disponible,
            desglose,
            sinMovimientos);
    }

    private static string ResolverMoneda(DatosEstadoFinanciero datos) =>
        datos.Aportes.Select(a => a.Moneda).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? datos.Ofertas.Select(o => o.Moneda).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? datos.Renovaciones.Select(r => r.Moneda).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? datos.Pagos.Select(p => p.Moneda).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? datos.Becas.Select(b => b.Moneda).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? MonedaPorDefecto;
}
