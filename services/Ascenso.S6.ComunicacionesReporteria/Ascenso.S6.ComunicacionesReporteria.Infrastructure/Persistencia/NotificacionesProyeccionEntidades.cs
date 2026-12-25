using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;

/// <summary>
/// Proyección local mínima de contactos de usuarios en s6_comunicaciones
/// alimentada desde UsuarioRegistrado.v1 (sin consultar schema de S1).
/// </summary>
public sealed class ContactoUsuarioNotificacionEntidad
{
    public Guid UsuarioId { get; set; }
    public string? Correo { get; set; }
    public string? Telefono { get; set; }
    public string? TipoUsuario { get; set; }
    public string? NombreCompleto { get; set; }
    public DateTimeOffset ActualizadoEnUtc { get; set; }
}

/// <summary>
/// Correlación local de ofertas, becas y postulaciones con su postulante, programa y ciclo.
/// </summary>
public sealed class CorrelacionReferenciaNotificacionEntidad
{
    public string TipoReferencia { get; set; } = string.Empty;
    public Guid ReferenciaId { get; set; }
    public Guid PostulanteId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid? CicloId { get; set; }
    public string? EstadoActual { get; set; }
    public DateTimeOffset ActualizadoEnUtc { get; set; }
}

/// <summary>
/// Relación local de coordinadores asignados a cada programa para avisos internos automáticos.
/// </summary>
public sealed class CoordinadorProgramaNotificacionEntidad
{
    public Guid ProgramaId { get; set; }
    public Guid CoordinadorUsuarioId { get; set; }
    public DateTimeOffset RegistradoEnUtc { get; set; }
}

/// <summary>
/// Proyección local de vencimientos activos en s6_comunicaciones para el job diario de recordatorios (HU-30.1).
/// </summary>
public sealed class VencimientoRecordatorioProyeccionEntidad
{
    public Guid Id { get; set; }
    public TipoPlazoRecordatorio TipoPlazo { get; set; }
    public Guid SujetoId { get; set; }
    public Guid DestinatarioId { get; set; }
    public Guid ProgramaId { get; set; }
    public string NombrePlazo { get; set; } = string.Empty;
    public DateOnly FechaLimiteUtc4 { get; set; }
    public string EstadoCaso { get; set; } = string.Empty;
    public bool Cumplido { get; set; }
    public DateTimeOffset ActualizadoEnUtc { get; set; }
}
