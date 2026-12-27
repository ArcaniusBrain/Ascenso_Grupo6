using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

/// <summary>Referencia local proyectada en S6 (postulación o beca) elegible para asociar consultas (R30, R44).</summary>
public sealed record ReferenciaConsultaDto(
    TipoSujetoConsulta Tipo,
    Guid ReferenciaId,
    Guid TitularUsuarioId,
    Guid ProgramaId,
    string? EstadoActual);

/// <summary>Sujeto opcional de una consulta expuesto en comandos y respuestas.</summary>
public sealed record SujetoConsultaDto(
    TipoSujetoConsulta Tipo,
    Guid ReferenciaId);

/// <summary>Mensaje individual dentro de la conversación de una consulta (texto plano).</summary>
public sealed record MensajeConsultaDto(
    Guid MensajeId,
    Guid AutorUsuarioId,
    string AutorRol,
    string Texto,
    DateTimeOffset EnviadoEnUtc);

/// <summary>Elemento resumido de una consulta dentro de la bandeja paginada.</summary>
public sealed record ResumenConsultaDto(
    Guid ConsultaId,
    Guid AutorUsuarioId,
    Guid ProgramaId,
    string Asunto,
    EstadoConsulta Estado,
    SujetoConsultaDto? Sujeto,
    int Version,
    DateTimeOffset CreadaEnUtc,
    DateTimeOffset ActualizadaEnUtc,
    DateTimeOffset? CerradaEnUtc,
    int CantidadMensajes);

/// <summary>Bandeja paginada de consultas autorizadas para el actor actual.</summary>
public sealed record BandejaConsultasPaginadaDto(
    IReadOnlyList<ResumenConsultaDto> Items,
    int Pagina,
    int TamanoPagina,
    int Total);

/// <summary>Detalle completo de una consulta con su conversación cronológica en texto plano.</summary>
public sealed record DetalleConsultaDto(
    Guid ConsultaId,
    Guid AutorUsuarioId,
    Guid ProgramaId,
    string Asunto,
    EstadoConsulta Estado,
    SujetoConsultaDto? Sujeto,
    int Version,
    DateTimeOffset CreadaEnUtc,
    DateTimeOffset ActualizadaEnUtc,
    DateTimeOffset? CerradaEnUtc,
    IReadOnlyList<MensajeConsultaDto> Mensajes);

/// <summary>Aviso ligero emitido en tiempo real tras confirmar cambios de una consulta en PostgreSQL (ADR-15).</summary>
public sealed record AvisoConsultaTiempoRealDto(
    string TipoEvento,
    Guid ConsultaId,
    Guid AutorUsuarioId,
    Guid ProgramaId,
    EstadoConsulta Estado,
    int Version,
    DateTimeOffset ActualizadaEnUtc,
    MensajeConsultaDto? Mensaje = null);

/// <summary>
/// Puerto de lectura sobre la correlación local de S6 (<c>s6_comunicaciones.notif_correlacion_referencias</c>)
/// para validar pertenencia de postulaciones y becas propias (incluidas <c>Inactiva</c>, R30) sin consultar S3 ni S4.
/// </summary>
public interface IConsultaReferenciasConsultas
{
    Task<IReadOnlyList<ReferenciaConsultaDto>> ListarReferenciasPorUsuarioAsync(
        Guid usuarioId,
        CancellationToken ct = default);

    Task<ReferenciaConsultaDto?> ObtenerReferenciaAsync(
        TipoSujetoConsulta tipo,
        Guid referenciaId,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto para emitir avisos ligeros en tiempo real de consultas (SignalR, ADR-15, ADR-28)
/// únicamente después de confirmar la transacción en PostgreSQL.
/// </summary>
public interface INotificadorTiempoRealConsultas
{
    Task NotificarConsultaCreadaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default);
    Task NotificarRespuestaRegistradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default);
    Task NotificarConsultaCerradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default);
}
