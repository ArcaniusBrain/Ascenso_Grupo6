namespace Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;

/// <summary>Formato soportado para la exportación del estado financiero (RF-23, HU-23.1).</summary>
public enum FormatoExportacionFinanciera
{
    CSV = 1,
    JSON = 2
}

/// <summary>Estado proyectado de una oferta para el cálculo de comprometido (HU-23.1 Esc. 10 y 11).</summary>
public enum EstadoOfertaFinanciera
{
    PENDIENTE = 1,
    ACEPTADA = 2,
    RECHAZADA = 3,
    EXPIRADA = 4
}

/// <summary>Estado proyectado de una solicitud de renovación (HU-23.1 Esc. 7).</summary>
public enum EstadoRenovacionFinanciera
{
    PENDIENTE = 1,
    APROBADA = 2,
    RECHAZADA = 3
}

/// <summary>Estado proyectado relevante de una beca para el desglose financiero (HU-23.1 Esc. 2, 3 y 12).</summary>
public enum EstadoBecaFinanciera
{
    Activa = 1,
    Suspendida = 2,
    Inactiva = 3,
    Revocada = 4
}

public sealed record HechoAporteFinanciero(
    Guid AporteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda);

public sealed record HechoOfertaFinanciera(
    Guid OfertaId,
    Guid ProgramaId,
    decimal MontoTotalReservado,
    decimal? MontoTotalAceptado,
    string Moneda,
    EstadoOfertaFinanciera Estado);

public sealed record TransicionBecaFinanciera(
    Guid EventId,
    EstadoBecaFinanciera Estado,
    DateTimeOffset OcurridoEnUtc);

public sealed record HechoBecaFinanciera(
    Guid BecaId,
    Guid ProgramaId,
    string? Moneda,
    IReadOnlyList<TransicionBecaFinanciera> Transiciones,
    decimal? MontoNoDesembolsadoRevocado)
{
    /// <summary>
    /// Estado vigente de la beca. <c>Revocada</c> es terminal y prevalece sin importar el orden de llegada
    /// de eventos anteriores.
    /// </summary>
    public EstadoBecaFinanciera? EstadoVigente()
    {
        if (MontoNoDesembolsadoRevocado.HasValue
            || Transiciones.Any(t => t.Estado == EstadoBecaFinanciera.Revocada))
        {
            return EstadoBecaFinanciera.Revocada;
        }

        if (Transiciones.Count == 0)
        {
            return null;
        }

        return Transiciones
            .OrderBy(t => t.OcurridoEnUtc)
            .ThenBy(t => t.EventId)
            .Last()
            .Estado;
    }
}

public sealed record HechoRenovacionFinanciera(
    Guid SolicitudRenovacionId,
    Guid BecaId,
    Guid ProgramaId,
    string CodigoPeriodo,
    bool ExcedeDuracionOriginal,
    decimal Monto,
    string Moneda,
    EstadoRenovacionFinanciera Estado);

public sealed record HechoPagoFinanciero(
    Guid PagoId,
    Guid BecaId,
    Guid? ProgramaId,
    decimal Monto,
    string Moneda,
    bool Confirmado,
    string? Incidencia,
    Guid? DesembolsoId = null,
    DateOnly? FechaPago = null,
    string? Destinatario = null,
    string? CodigoPeriodo = null)
{
    /// <summary>
    /// Solo los pagos confirmados sin incidencia (ni FALLIDO ni DEVUELTO) suman al desembolsado (HU-23.1 Esc. 4).
    /// </summary>
    public bool CuentaComoDesembolsado => Confirmado && string.IsNullOrWhiteSpace(Incidencia);
}

public sealed record DatosEstadoFinanciero(
    Guid ProgramaId,
    IReadOnlyList<HechoAporteFinanciero> Aportes,
    IReadOnlyList<HechoOfertaFinanciera> Ofertas,
    IReadOnlyList<HechoBecaFinanciera> Becas,
    IReadOnlyList<HechoRenovacionFinanciera> Renovaciones,
    IReadOnlyList<HechoPagoFinanciero> Pagos);

/// <summary>Conteos estrictamente agregados por estado de beca, ofertas y renovaciones pendientes.</summary>
public sealed record DesgloseBecasEstado(
    int Activas,
    int Suspendidas,
    int Inactivas,
    int Revocadas,
    int OfertasPendientesCantidad,
    int RenovacionesPendientesCantidad);

/// <summary>
/// Resultado agregado del estado financiero de un programa. No contiene cédula, nombre de becario,
/// ingreso familiar ni ningún dato socioeconómico individual (HU-23.1 Esc. 9).
/// </summary>
public sealed record ResultadoEstadoFinanciero(
    Guid ProgramaId,
    string Moneda,
    decimal PresupuestoTotal,
    decimal Comprometido,
    decimal ComprometidoBecas,
    decimal ComprometidoOfertasPendientes,
    decimal ComprometidoRenovacionesPendientes,
    decimal Desembolsado,
    decimal Disponible,
    DesgloseBecasEstado DesgloseBecas,
    bool SinMovimientos);
