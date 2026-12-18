using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;

// Documentos MongoDB del modelo de lectura consolidado_institucional (DDD §18.2, design D2).
// Los identificadores se guardan como texto para no depender de la representación binaria de Guid del driver.

[BsonIgnoreExtraElements]
public sealed class PeriodoDocumento
{
    [BsonId] public string Codigo { get; set; } = string.Empty;
    [BsonElement("registrado")] public bool Registrado { get; set; }
    [BsonElement("marcadoActualDesdeUtc")] public List<DateTime> MarcadoActualDesdeUtc { get; set; } = [];
}

[BsonIgnoreExtraElements]
public sealed class PostulacionDocumento
{
    [BsonId] public string PostulacionId { get; set; } = string.Empty;
    [BsonElement("postulanteId")] public string PostulanteId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;
    [BsonElement("universidadId")] public string UniversidadId { get; set; } = string.Empty;
    [BsonElement("carrera")] public string Carrera { get; set; } = string.Empty;
    [BsonElement("carreraNormalizada")] public string CarreraNormalizada { get; set; } = string.Empty;
    [BsonElement("recibidaEnUtc")] public DateTime RecibidaEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class TransicionDocumento
{
    [BsonElement("codigoPeriodo")] public string? CodigoPeriodo { get; set; }
    [BsonElement("estado")] public string Estado { get; set; } = string.Empty;
    [BsonElement("ocurridoEnUtc")] public DateTime OcurridoEnUtc { get; set; }
    [BsonElement("eventId")] public string EventId { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class BecaDocumento
{
    [BsonId] public string BecaId { get; set; } = string.Empty;
    [BsonElement("postulanteId")] public string PostulanteId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("postulacionId")] public string? PostulacionId { get; set; }
    [BsonElement("universidadIdBeca")] public string? UniversidadIdBeca { get; set; }
    [BsonElement("transiciones")] public List<TransicionDocumento> Transiciones { get; set; } = [];
}

[BsonIgnoreExtraElements]
public sealed class PagoDocumento
{
    [BsonId] public string PagoId { get; set; } = string.Empty;
    [BsonElement("becaId")] public string BecaId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string? ProgramaId { get; set; }
    [BsonElement("codigoPeriodo")] public string? CodigoPeriodo { get; set; }

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
    [BsonElement("confirmado")] public bool Confirmado { get; set; }
    [BsonElement("incidencia")] public string? Incidencia { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class AporteDocumento
{
    [BsonId] public string AporteId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class InboxDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("consumidor")] public string Consumidor { get; set; } = string.Empty;
    [BsonElement("eventId")] public string EventId { get; set; } = string.Empty;
    [BsonElement("eventType")] public string EventType { get; set; } = string.Empty;
    [BsonElement("procesadoEnUtc")] public DateTime ProcesadoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class MontoDocumento
{
    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class SolicitudInstitucionalDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("desglose")] public string Desglose { get; set; } = string.Empty;
    [BsonElement("valorDesglose")] public string? ValorDesglose { get; set; }
    [BsonElement("solicitadoPorUsuarioId")] public string SolicitadoPorUsuarioId { get; set; } = string.Empty;
    [BsonElement("estado")] public string Estado { get; set; } = string.Empty;
    [BsonElement("mensajeEstado")] public string? MensajeEstado { get; set; }
    [BsonElement("solicitadoEnUtc")] public DateTime SolicitadoEnUtc { get; set; }
    [BsonElement("completadoEnUtc")] public DateTime? CompletadoEnUtc { get; set; }
    [BsonElement("totalPostulantes")] public int? TotalPostulantes { get; set; }
    [BsonElement("becariosActivos")] public int? BecariosActivos { get; set; }
    [BsonElement("presupuestoGestionado")] public List<MontoDocumento>? PresupuestoGestionado { get; set; }
    [BsonElement("presupuestoDesembolsado")] public List<MontoDocumento>? PresupuestoDesembolsado { get; set; }
    [BsonElement("mensajeSinDatos")] public string? MensajeSinDatos { get; set; }
    [BsonElement("motivoSinDesgloseMonetario")] public string? MotivoSinDesgloseMonetario { get; set; }
    [BsonElement("actualizadoEnUtc")] public DateTime? ActualizadoEnUtc { get; set; }
}
