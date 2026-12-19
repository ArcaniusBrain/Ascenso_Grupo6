namespace Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

/// <summary>
/// Estados de la beca tal como los ve el modelo de lectura (máquina de estados de S4, C3).
/// </summary>
public enum EstadoBecaProyectado
{
    Otorgada = 1,
    Activa = 2,
    Suspendida = 3,
    Renovada = 4,
    Inactiva = 5,
    Concluida = 6,
    Revocada = 7
}

/// <summary>
/// Postulación recibida, con la universidad y la carrera de la copia del perfil tomada al enviar (HU-34.1).
/// </summary>
public sealed record HechoPostulacion(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    Guid UniversidadId,
    string Carrera,
    DateTimeOffset RecibidaEnUtc)
{
    public string CarreraNormalizada => NormalizadorCarrera.Normalizar(Carrera);
}

/// <summary>
/// Cambio de estado de una beca ubicado en un periodo. <see cref="CodigoPeriodo"/> es nulo cuando el evento no
/// traía periodo y S6 no tenía un periodo actual al que asignarlo.
/// </summary>
public sealed record TransicionBeca(
    string? CodigoPeriodo,
    EstadoBecaProyectado Estado,
    DateTimeOffset OcurridoEnUtc,
    Guid EventId);

/// <summary>
/// Beca con su historial de transiciones. «Becario activo» se deriva de este historial y no de una marca
/// independiente (Anexo A HU-34.1).
/// </summary>
public sealed class HechoBeca
{
    public HechoBeca(
        Guid becaId,
        Guid postulanteId,
        Guid programaId,
        Guid? postulacionId,
        Guid? universidadIdBeca,
        IEnumerable<TransicionBeca> transiciones)
    {
        BecaId = becaId;
        PostulanteId = postulanteId;
        ProgramaId = programaId;
        PostulacionId = postulacionId;
        UniversidadIdBeca = universidadIdBeca;
        Transiciones = transiciones.ToList();
    }

    public Guid BecaId { get; }
    public Guid PostulanteId { get; }
    public Guid ProgramaId { get; }
    public Guid? PostulacionId { get; }
    public Guid? UniversidadIdBeca { get; }
    public IReadOnlyList<TransicionBeca> Transiciones { get; }

    /// <summary>
    /// Estado de la beca en el periodo: la última transición con periodo menor o igual, ordenada por
    /// (periodo, instante) y no por orden de llegada (design D4). Nulo si la beca no existía todavía.
    /// </summary>
    public EstadoBecaProyectado? EstadoEn(CodigoPeriodoComparable periodo)
    {
        TransicionBeca? ultima = null;
        CodigoPeriodoComparable? periodoUltima = null;

        foreach (var transicion in Transiciones)
        {
            if (!CodigoPeriodoComparable.TryCrear(transicion.CodigoPeriodo, out var periodoTransicion)
                || periodoTransicion!.CompareTo(periodo) > 0)
            {
                continue;
            }

            if (ultima is null || EsPosterior(periodoTransicion, transicion, periodoUltima!, ultima))
            {
                ultima = transicion;
                periodoUltima = periodoTransicion;
            }
        }

        return ultima?.Estado;
    }

    /// <summary>Estado más reciente sin fijar periodo (vista general cuando no hay periodo actual).</summary>
    public EstadoBecaProyectado? EstadoMasReciente()
    {
        TransicionBeca? ultima = null;
        CodigoPeriodoComparable? periodoUltima = null;

        foreach (var transicion in Transiciones)
        {
            CodigoPeriodoComparable.TryCrear(transicion.CodigoPeriodo, out var periodoTransicion);
            if (ultima is null || EsPosteriorConNulos(periodoTransicion, transicion, periodoUltima, ultima))
            {
                ultima = transicion;
                periodoUltima = periodoTransicion;
            }
        }

        return ultima?.Estado;
    }

    private static bool EsPosterior(
        CodigoPeriodoComparable periodo,
        TransicionBeca transicion,
        CodigoPeriodoComparable periodoUltima,
        TransicionBeca ultima)
    {
        var cmp = periodo.CompareTo(periodoUltima);
        return cmp > 0 || (cmp == 0 && transicion.OcurridoEnUtc >= ultima.OcurridoEnUtc);
    }

    private static bool EsPosteriorConNulos(
        CodigoPeriodoComparable? periodo,
        TransicionBeca transicion,
        CodigoPeriodoComparable? periodoUltima,
        TransicionBeca ultima)
    {
        if (periodo is not null && periodoUltima is not null)
        {
            return EsPosterior(periodo, transicion, periodoUltima, ultima);
        }

        return transicion.OcurridoEnUtc >= ultima.OcurridoEnUtc;
    }
}

/// <summary>
/// Pago de un desembolso. Solo cuenta como desembolsado si se confirmó y no se marcó después como fallido o
/// devuelto (HU-20.1, HU-20.2). La resolución de una incidencia llega como un pago nuevo confirmado.
/// </summary>
public sealed record HechoPago(
    Guid PagoId,
    Guid BecaId,
    Guid? ProgramaId,
    string? CodigoPeriodo,
    decimal Monto,
    string Moneda,
    bool Confirmado,
    string? Incidencia)
{
    public bool CuentaComoDesembolsado => Confirmado && Incidencia is null;
}

/// <summary>
/// Aporte de un donante a un programa en un periodo. Su suma es el presupuesto gestionado (design D6).
/// </summary>
public sealed record HechoAporte(
    Guid AporteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda);

/// <summary>Hechos proyectados con los que se calcula el consolidado.</summary>
public sealed record DatosConsolidado(
    IReadOnlyList<HechoPostulacion> Postulaciones,
    IReadOnlyList<HechoBeca> Becas,
    IReadOnlyList<HechoPago> Pagos,
    IReadOnlyList<HechoAporte> Aportes,
    string? PeriodoActual)
{
    public static DatosConsolidado Vacios { get; } = new([], [], [], [], null);
}
