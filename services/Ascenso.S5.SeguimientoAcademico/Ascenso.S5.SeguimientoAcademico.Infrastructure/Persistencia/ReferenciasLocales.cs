namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

// Tablas de referencia locales de S5 (ACL, design.md §4). No son agregados: copian datos de otros servicios
// recibidos por eventos (Inbox) o sembrados en desarrollo mientras su productor no publique el evento.

/// <summary>Beca conocida por S5 (fuente: BecaActivada.v1 de S4).</summary>
public sealed class ReferenciaBecaSeguimiento
{
    public Guid BecaId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid? UniversidadId { get; set; }
    public Guid PostulanteId { get; set; }
    public Guid PropietarioUsuarioId { get; set; }
    public string CodigoPeriodo { get; set; } = string.Empty;
}

/// <summary>Periodo académico registrado (fuente: PeriodoAbierto.v1 y PeriodoMarcadoActual.v1 de S2, y siembra).</summary>
public sealed class ReferenciaPeriodoRegistrado
{
    public string CodigoPeriodo { get; set; } = string.Empty;
}

/// <summary>Universidad aliada (fuente: ConvenioUniversidadActualizado.v1 de S2; siembra en desarrollo).</summary>
public sealed class ReferenciaUniversidadAliada
{
    public Guid UniversidadId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string ViaDatosAcademicos { get; set; } = string.Empty;

    /// <summary>Fecha de la foto de S2; nula si la fila viene de la siembra.</summary>
    public DateTimeOffset? ActualizadoEnUtc { get; set; }
}

/// <summary>Persona becaria, solo su nombre (fuente pendiente en S3; siembra en desarrollo).</summary>
public sealed class ReferenciaPersonaBecaria
{
    public Guid PostulanteId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
}

/// <summary>
/// Condiciones de permanencia vigentes de un programa (fuente: CondicionesPermanenciaConfiguradas.v1 de S2; RF-25,
/// design.md §3). Foto completa que se reemplaza; los reportes exigidos se guardan separados por "||", como en S2.
/// </summary>
public sealed class ReferenciaCondicionesPrograma
{
    public const string SeparadorReportes = "||";

    public Guid ProgramaId { get; set; }
    public decimal PromedioMinimo { get; set; }
    public bool ExigeHorasServicio { get; set; }
    public int? HorasServicio { get; set; }
    public string ReportesExigidos { get; set; } = string.Empty;
    public DateTimeOffset ActualizadoEnUtc { get; set; }
}
