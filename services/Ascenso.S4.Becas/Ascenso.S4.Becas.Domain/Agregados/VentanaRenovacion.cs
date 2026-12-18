using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Agregado VentanaRenovacion (DDD_v3.3 §11a, RF-26, HU-26.1): rango de fechas en el que los becarios de un programa
/// pueden solicitar la renovación para un periodo académico. Una sola ventana por programa y periodo; se evalúa en
/// UTC-4 con el día de cierre incluido hasta las 23:59 (R20).
/// </summary>
public sealed class VentanaRenovacion : RaizDeAgregado<Guid>
{
    public Guid ProgramaId { get; private set; }
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public VentanaFechas Fechas { get; private set; } = null!;
    public Guid DefinidaPor { get; private set; }
    public DateTimeOffset DefinidaUtc { get; private set; }

    /// <summary>
    /// Momento en que el proceso de cierre terminó de resolver las becas del programa para el periodo (RF-26, HU-26.2).
    /// Nulo mientras la ventana esté abierta o queden solicitudes pendientes.
    /// </summary>
    public DateTimeOffset? CierreCompletadoUtc { get; private set; }

    private VentanaRenovacion()
    {
    }

    private VentanaRenovacion(
        Guid id,
        Guid programaId,
        CodigoPeriodo periodo,
        VentanaFechas fechas,
        Guid definidaPor,
        DateTimeOffset definidaUtc)
        : base(id)
    {
        ProgramaId = programaId;
        Periodo = periodo;
        Fechas = fechas;
        DefinidaPor = definidaPor;
        DefinidaUtc = definidaUtc;
    }

    /// <summary>
    /// Define la ventana de renovación de un programa para un periodo (HU-26.1 E1). Rechaza el cierre anterior a la
    /// apertura con el literal de FA-1; una ventana de un solo día (apertura igual a cierre) se acepta.
    /// </summary>
    public static VentanaRenovacion Definir(
        Guid id,
        Guid programaId,
        CodigoPeriodo periodo,
        DateOnly apertura,
        DateOnly cierre,
        Guid definidaPor,
        DateTimeOffset ahoraUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la ventana de renovación es obligatorio.", "VENTANA_ID_INVALIDO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del programa es obligatorio.", "PROGRAMA_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);

        // Literal de HU-26.1 FA-1, validado antes de VentanaFechas, cuyo mensaje genérico no es el de la HU.
        if (cierre < apertura)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CierreVentanaAnteriorApertura, "VENTANA_FECHAS_INCOHERENTES");
        }

        return new VentanaRenovacion(
            id,
            programaId,
            periodo,
            new VentanaFechas(apertura, cierre),
            definidaPor,
            ahoraUtc);
    }

    /// <summary>La ventana admite solicitudes en este instante (UTC-4, cierre incluido hasta las 23:59).</summary>
    public bool EstaAbierta(DateTimeOffset ahoraUtc) => Fechas.Contiene(ahoraUtc);

    /// <summary>
    /// Elige la ventana vigente de un programa (HU-26.1 E3, E9): la abierta ahora; si no hay, la próxima por abrir
    /// (la de apertura más cercana); si no, la última cerrada (la de cierre más reciente).
    /// </summary>
    public static VentanaRenovacion? ElegirVigente(IEnumerable<VentanaRenovacion> ventanas, DateTimeOffset ahoraUtc)
    {
        var lista = ventanas.ToList();
        return lista.Where(v => v.EstaAbierta(ahoraUtc)).OrderBy(v => v.Fechas.Cierre).FirstOrDefault()
            ?? lista.Where(v => !v.EstaAbierta(ahoraUtc) && !v.EstaCerrada(ahoraUtc)).OrderBy(v => v.Fechas.Apertura).FirstOrDefault()
            ?? lista.Where(v => v.EstaCerrada(ahoraUtc)).OrderByDescending(v => v.Fechas.Cierre).FirstOrDefault();
    }

    /// <summary>
    /// Marca la ventana como resuelta por el proceso de cierre (HU-26.2). Exige que ya haya pasado el día de cierre
    /// completo en UTC-4; si ya estaba marcada, no hace nada.
    /// </summary>
    public void MarcarCierreCompletado(DateTimeOffset ahoraUtc)
    {
        if (!EstaCerrada(ahoraUtc))
        {
            throw new ExcepcionDeDominio(
                "La ventana de renovación aún no ha cerrado.",
                "VENTANA_RENOVACION_NO_CERRADA");
        }

        if (CierreCompletadoUtc is not null)
        {
            return;
        }

        CierreCompletadoUtc = ahoraUtc;
        IncrementarVersion();
    }

    /// <summary>Ya pasó el día de cierre completo en UTC-4.</summary>
    public bool EstaCerrada(DateTimeOffset ahoraUtc) => Fechas.EstaVencida(ahoraUtc);
}
