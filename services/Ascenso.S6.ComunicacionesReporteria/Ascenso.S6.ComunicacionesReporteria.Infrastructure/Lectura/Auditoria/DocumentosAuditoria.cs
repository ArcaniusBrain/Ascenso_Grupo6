using MongoDB.Bson.Serialization.Attributes;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;

// Documentos BSON del modelo de lectura de auditoría (RF-36, HU-36.1, design D2).
// `aud_decisiones` es estrictamente append-only y NO almacena `DatosResumenJson` crudo.

[BsonIgnoreExtraElements]
public sealed class DecisionAuditoriaDocumento
{
    [BsonId] public string RegistroDecisionId { get; set; } = string.Empty;
    [BsonElement("tipoDecision")] public string TipoDecision { get; set; } = string.Empty;
    [BsonElement("tipoSujeto")] public string TipoSujeto { get; set; } = string.Empty;
    [BsonElement("sujetoId")] public string SujetoId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string? ProgramaId { get; set; }
    [BsonElement("propietarioUsuarioId")] public string? PropietarioUsuarioId { get; set; }
    [BsonElement("actorUsuarioId")] public string? ActorUsuarioId { get; set; }
    [BsonElement("actorRol")] public string ActorRol { get; set; } = string.Empty;
    [BsonElement("actorEsSistema")] public bool ActorEsSistema { get; set; }
    [BsonElement("ocurridoEnUtc")] public DateTime OcurridoEnUtc { get; set; }
    [BsonElement("justificacion")] public string Justificacion { get; set; } = string.Empty;
    [BsonElement("estadoAnterior")] public string? EstadoAnterior { get; set; }
    [BsonElement("estadoNuevo")] public string? EstadoNuevo { get; set; }
    [BsonElement("servicioOrigen")] public string ServicioOrigen { get; set; } = string.Empty;
    [BsonElement("pagoIdExtraido")] public string? PagoIdExtraido { get; set; }
    [BsonElement("metodoPagoExtraido")] public string? MetodoPagoExtraido { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ExportacionAuditoriaDocumento
{
    [BsonId] public string ExportacionId { get; set; } = string.Empty;
    [BsonElement("tipo")] public string Tipo { get; set; } = string.Empty;
    [BsonElement("programaId")] public string? ProgramaId { get; set; }
    [BsonElement("formato")] public string Formato { get; set; } = string.Empty;
    [BsonElement("estado")] public string Estado { get; set; } = string.Empty;
    [BsonElement("mensajeEstado")] public string MensajeEstado { get; set; } = string.Empty;
    [BsonElement("nombreArchivo")] public string? NombreArchivo { get; set; }
    [BsonElement("contentType")] public string? ContentType { get; set; }
    [BsonElement("tamanoBytes")] public long? TamanoBytes { get; set; }
    [BsonElement("solicitadoPorUsuarioId")] public string SolicitadoPorUsuarioId { get; set; } = string.Empty;
    [BsonElement("solicitadoEnUtc")] public DateTime SolicitadoEnUtc { get; set; }
    [BsonElement("completadoEnUtc")] public DateTime? CompletadoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ArchivoExportacionAuditoriaDocumento
{
    [BsonId] public string ExportacionId { get; set; } = string.Empty;
    [BsonElement("nombreArchivo")] public string NombreArchivo { get; set; } = string.Empty;
    [BsonElement("contentType")] public string ContentType { get; set; } = string.Empty;
    [BsonElement("contenidoBytes")] public byte[] ContenidoBytes { get; set; } = [];
    [BsonElement("creadoEnUtc")] public DateTime CreadoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class InboxAuditoriaDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("consumidor")] public string Consumidor { get; set; } = string.Empty;
    [BsonElement("eventId")] public string EventId { get; set; } = string.Empty;
    [BsonElement("eventType")] public string EventType { get; set; } = string.Empty;
    [BsonElement("procesadoEnUtc")] public DateTime ProcesadoEnUtc { get; set; }
}
