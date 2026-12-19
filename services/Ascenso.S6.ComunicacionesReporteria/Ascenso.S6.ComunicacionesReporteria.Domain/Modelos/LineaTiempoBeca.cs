namespace Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

/// <summary>
/// Categoría visible de un evento de la línea de tiempo de una beca (RF-28, HU-28.1).
/// </summary>
public enum CategoriaEventoLineaTiempo
{
    OTORGAMIENTO = 1,
    COMPROMISO = 2,
    CAMBIO_ESTADO = 3,
    SUSPENSION = 4,
    INACTIVACION = 5,
    DESEMBOLSO = 6,
    SEGUIMIENTO_ACADEMICO = 7,
    RENOVACION = 8,
    OTRO = 9
}

/// <summary>
/// Audiencia para la que se arma el detalle de un evento (decisión 7 de consultar-linea-tiempo-beca).
/// </summary>
public enum AudienciaLineaTiempo
{
    INTERNA = 1,
    BECARIO = 2
}

/// <summary>
/// Cabecera del modelo de lectura linea_tiempo_beca (DDD v3.3 §18, D-10): identifica la beca,
/// su programa y su titular, que se usan para aplicar el alcance en la consulta (ADR-11).
/// Los datos pueden llegar incompletos y en cualquier orden; solo se completan valores nulos.
/// </summary>
public sealed class CabeceraLineaTiempoBeca
{
    public Guid BecaId { get; }
    public Guid? ProgramaId { get; private set; }
    public Guid? PropietarioUsuarioId { get; private set; }
    public DateTimeOffset? OtorgadaEnUtc { get; private set; }
    public DateTimeOffset ActualizadoEnUtc { get; private set; }

    public CabeceraLineaTiempoBeca(
        Guid becaId,
        Guid? programaId,
        Guid? propietarioUsuarioId,
        DateTimeOffset? otorgadaEnUtc,
        DateTimeOffset actualizadoEnUtc)
    {
        if (becaId == Guid.Empty)
        {
            throw new ArgumentException("La beca de la línea de tiempo es obligatoria.", nameof(becaId));
        }

        BecaId = becaId;
        ProgramaId = Normalizar(programaId);
        PropietarioUsuarioId = Normalizar(propietarioUsuarioId);
        OtorgadaEnUtc = otorgadaEnUtc;
        ActualizadoEnUtc = actualizadoEnUtc;
    }

    public static CabeceraLineaTiempoBeca Crear(Guid becaId, DateTimeOffset ahoraUtc) =>
        new(becaId, null, null, null, ahoraUtc);

    /// <summary>
    /// Completa programa y titular solo si aún no se conocen. Nunca sobrescribe un valor conocido.
    /// Devuelve true si algún valor recibido contradice al ya guardado (se conserva el primero).
    /// </summary>
    public bool Completar(Guid? programaId, Guid? propietarioUsuarioId, DateTimeOffset ahoraUtc)
    {
        var conflicto = false;
        var programa = Normalizar(programaId);
        var propietario = Normalizar(propietarioUsuarioId);

        if (programa is not null)
        {
            if (ProgramaId is null)
            {
                ProgramaId = programa;
            }
            else if (ProgramaId != programa)
            {
                conflicto = true;
            }
        }

        if (propietario is not null)
        {
            if (PropietarioUsuarioId is null)
            {
                PropietarioUsuarioId = propietario;
            }
            else if (PropietarioUsuarioId != propietario)
            {
                conflicto = true;
            }
        }

        Tocar(ahoraUtc);
        return conflicto;
    }

    /// <summary>Fija la fecha de otorgamiento; si llega otro otorgamiento se conserva el más antiguo.</summary>
    public void RegistrarOtorgamiento(DateTimeOffset ocurridoEnUtc, DateTimeOffset ahoraUtc)
    {
        if (OtorgadaEnUtc is null || ocurridoEnUtc < OtorgadaEnUtc)
        {
            OtorgadaEnUtc = ocurridoEnUtc;
        }

        Tocar(ahoraUtc);
    }

    private void Tocar(DateTimeOffset ahoraUtc)
    {
        if (ahoraUtc > ActualizadoEnUtc)
        {
            ActualizadoEnUtc = ahoraUtc;
        }
    }

    private static Guid? Normalizar(Guid? valor) => valor is { } g && g != Guid.Empty ? g : null;
}

/// <summary>
/// Evento inmutable de la línea de tiempo, proyectado desde un RegistroDecision (RF-35, HU-35.1).
/// No existe ninguna operación para editarlo ni eliminarlo (HU-28.1 FA-5).
/// </summary>
public sealed record EventoLineaTiempo(
    Guid RegistroDecisionId,
    Guid BecaId,
    string TipoDecision,
    CategoriaEventoLineaTiempo Categoria,
    DateTimeOffset OcurridoEnUtc,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string Justificacion,
    string ActorRol,
    bool ActorEsSistema,
    string ServicioOrigen,
    string? DatosResumenJson)
{
    /// <summary>Desempate del orden cronológico: el otorgamiento va antes que el resto en el mismo instante.</summary>
    public int RangoCategoria => Categoria == CategoriaEventoLineaTiempo.OTORGAMIENTO ? 0 : 1;
}

/// <summary>
/// Resumen de una beca consultable, para elegirla antes de ver su línea de tiempo (HU-28.1 FA-2).
/// </summary>
public sealed record BecaConsultableLineaTiempo(
    Guid BecaId,
    Guid? ProgramaId,
    DateTimeOffset? OtorgadaEnUtc,
    string? EstadoActual,
    int CantidadEventos);

/// <summary>
/// Detalle de un evento ya filtrado para una audiencia (lista blanca, decisión 7).
/// </summary>
public sealed record DetalleEventoLineaTiempo(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    string Tipo,
    string Etiqueta,
    CategoriaEventoLineaTiempo Categoria,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string? Justificacion,
    string? ActorRol,
    IReadOnlyDictionary<string, string?> Campos);
