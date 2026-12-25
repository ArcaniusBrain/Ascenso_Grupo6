using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

/// <summary>
/// Mensaje concreto a entregar por un adaptador de canal (ADR-20).
/// </summary>
public sealed record MensajeNotificacion(
    Guid RegistroEnvioId,
    CanalNotificacionTipo Canal,
    string DestinatarioDireccion,
    string Asunto,
    string Cuerpo);

/// <summary>
/// Resultado del intento de entrega en un canal externo.
/// </summary>
public sealed record ResultadoEnvioCanal(
    bool Exitoso,
    string? DetalleError = null);

/// <summary>
/// Puerto extensible de canales de notificación en S6 (ADR-20).
/// Reutilizable para RF-29, RF-30 y RF-31 (HU-31.1).
/// </summary>
public interface ICanalNotificacion
{
    CanalNotificacionTipo Canal { get; }

    Task<ResultadoEnvioCanal> EnviarAsync(
        MensajeNotificacion mensaje,
        CancellationToken ct = default);
}

/// <summary>
/// Cola asíncrona en segundo plano para desacoplar el despacho de envíos (HU-29.2).
/// </summary>
public interface IColaDespachoNotificaciones
{
    ValueTask EncolarEnvioAsync(Guid registroEnvioId, CancellationToken ct = default);

    ValueTask EncolarEnviosAsync(IReadOnlyCollection<Guid> registroEnvioIds, CancellationToken ct = default);
}

/// <summary>
/// Vencimiento activo candidato a recibir recordatorio diario (RF-30 · HU-30.1).
/// </summary>
public sealed record VencimientoRecordatorioDto(
    TipoPlazoRecordatorio TipoPlazo,
    Guid SujetoId,
    Guid DestinatarioId,
    Guid ProgramaId,
    string NombrePlazo,
    DateOnly FechaLimiteUtc4,
    string EstadoCaso,
    bool Cumplido);

/// <summary>
/// Puerto de lectura de vencimientos activos para recordatorios diarios en S6 (HU-30.1).
/// Lee exclusivamente de proyecciones locales de S6 sin acceder a schemas de S4 ni S5.
/// </summary>
public interface IConsultaVencimientosRecordatorios
{
    Task<IReadOnlyList<VencimientoRecordatorioDto>> ListarVencimientosActivosAsync(
        DateOnly fechaHoyUtc4,
        int maxAnticipacionDias,
        CancellationToken ct = default);
}

/// <summary>
/// Datos de contacto proyectados localmente en S6 a partir de eventos de S1.
/// </summary>
public sealed record ContactoUsuarioNotificacion(
    Guid UsuarioId,
    string? Correo,
    string? Telefono,
    string? TipoUsuario,
    string? NombreCompleto = null);

/// <summary>
/// Correlación local entre ofertas, becas o postulaciones y su postulante/programa/ciclo.
/// </summary>
public sealed record CorrelacionReferenciaNotificacion(
    string TipoReferencia,
    Guid ReferenciaId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid? CicloId = null,
    string? EstadoActual = null);

/// <summary>
/// Repositorio de tablas ligeras de correlación en s6_comunicaciones para resolver
/// contactos, referencias de entidades y coordinadores por programa.
/// </summary>
public interface IRepositorioCorrelacionNotificaciones
{
    Task<ContactoUsuarioNotificacion?> ObtenerContactoUsuarioAsync(
        Guid usuarioId,
        CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, ContactoUsuarioNotificacion>> ObtenerContactosUsuariosAsync(
        IReadOnlyCollection<Guid> usuarioIds,
        CancellationToken ct = default);

    Task UpsertContactoUsuarioAsync(
        ContactoUsuarioNotificacion contacto,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default);

    Task<CorrelacionReferenciaNotificacion?> ObtenerReferenciaAsync(
        string tipoReferencia,
        Guid referenciaId,
        CancellationToken ct = default);

    Task UpsertReferenciaAsync(
        CorrelacionReferenciaNotificacion referencia,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListarCoordinadoresDeProgramaAsync(
        Guid programaId,
        CancellationToken ct = default);

    Task RegistrarCoordinadorDeProgramaAsync(
        Guid programaId,
        Guid coordinadorUsuarioId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default);

    Task<IReadOnlyList<CorrelacionReferenciaNotificacion>> ListarPostulacionesPorCicloAsync(
        Guid cicloId,
        Guid programaId,
        CancellationToken ct = default);
}
