using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

// Documentos BSON del modelo de lectura estado_financiero (RF-23, HU-23.1, design D2).
// Todos los identificadores se guardan como texto; los montos usan Decimal128.
// Ningún documento almacena cédula, ingreso familiar ni datos socioeconómicos individuales.

[BsonIgnoreExtraElements]
public sealed class AporteFinancieroDocumento
{
    [BsonId] public string AporteId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
    [BsonElement("registradoEnUtc")] public DateTime RegistradoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class OfertaFinancieraDocumento
{
    [BsonId] public string OfertaId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;

    [BsonElement("montoTotalReservado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal MontoTotalReservado { get; set; }

    [BsonElement("montoTotalAceptado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? MontoTotalAceptado { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
    [BsonElement("estadoFinal")] public string? EstadoFinal { get; set; }
    [BsonElement("ocurridoEnUtc")] public DateTime OcurridoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class TransicionBecaFinancieraDocumento
{
    [BsonElement("eventId")] public string EventId { get; set; } = string.Empty;
    [BsonElement("estado")] public string Estado { get; set; } = string.Empty;
    [BsonElement("ocurridoEnUtc")] public DateTime OcurridoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class BecaFinancieraDocumento
{
    [BsonId] public string BecaId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("moneda")] public string? Moneda { get; set; }
    [BsonElement("transiciones")] public List<TransicionBecaFinancieraDocumento> Transiciones { get; set; } = [];

    [BsonElement("montoNoDesembolsadoRevocado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal? MontoNoDesembolsadoRevocado { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class RenovacionFinancieraDocumento
{
    [BsonId] public string SolicitudRenovacionId { get; set; } = string.Empty;
    [BsonElement("becaId")] public string BecaId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;
    [BsonElement("excedeDuracionOriginal")] public bool ExcedeDuracionOriginal { get; set; }

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
    [BsonElement("estadoFinal")] public string? EstadoFinal { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class PagoFinancieroDocumento
{
    [BsonId] public string PagoId { get; set; } = string.Empty;
    [BsonElement("becaId")] public string BecaId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string? ProgramaId { get; set; }

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
    [BsonElement("confirmado")] public bool Confirmado { get; set; }
    [BsonElement("incidencia")] public string? Incidencia { get; set; }
    [BsonElement("desembolsoId")] public string? DesembolsoId { get; set; }
    [BsonElement("fechaPago")] public string? FechaPago { get; set; }
    [BsonElement("destinatario")] public string? Destinatario { get; set; }
    [BsonElement("codigoPeriodo")] public string? CodigoPeriodo { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class DesgloseBecasDocumento
{
    [BsonElement("activas")] public int Activas { get; set; }
    [BsonElement("suspendidas")] public int Suspendidas { get; set; }
    [BsonElement("inactivas")] public int Inactivas { get; set; }
    [BsonElement("revocadas")] public int Revocadas { get; set; }
    [BsonElement("ofertasPendientesCantidad")] public int OfertasPendientesCantidad { get; set; }
    [BsonElement("renovacionesPendientesCantidad")] public int RenovacionesPendientesCantidad { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class SnapshotFinancieroDocumento
{
    [BsonId] public string SnapshotId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;

    [BsonElement("presupuestoTotal")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal PresupuestoTotal { get; set; }

    [BsonElement("comprometido")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Comprometido { get; set; }

    [BsonElement("comprometidoBecas")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ComprometidoBecas { get; set; }

    [BsonElement("comprometidoOfertasPendientes")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ComprometidoOfertasPendientes { get; set; }

    [BsonElement("comprometidoRenovacionesPendientes")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ComprometidoRenovacionesPendientes { get; set; }

    [BsonElement("desembolsado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Desembolsado { get; set; }

    [BsonElement("disponible")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Disponible { get; set; }

    [BsonElement("desgloseBecas")] public DesgloseBecasDocumento DesgloseBecas { get; set; } = new();
    [BsonElement("sinMovimientos")] public bool SinMovimientos { get; set; }
    [BsonElement("calculadoEnUtc")] public DateTime CalculadoEnUtc { get; set; }
    [BsonElement("creadoPorUsuarioId")] public string CreadoPorUsuarioId { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class ExportacionFinancieraDocumento
{
    [BsonId] public string ExportacionId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("snapshotId")] public string SnapshotId { get; set; } = string.Empty;
    [BsonElement("formato")] public string Formato { get; set; } = string.Empty;
    [BsonElement("estado")] public string Estado { get; set; } = string.Empty;
    [BsonElement("mensajeEstado")] public string? MensajeEstado { get; set; }
    [BsonElement("nombreArchivo")] public string? NombreArchivo { get; set; }
    [BsonElement("contentType")] public string? ContentType { get; set; }
    [BsonElement("tamanoBytes")] public long? TamanoBytes { get; set; }
    [BsonElement("solicitadoPorUsuarioId")] public string SolicitadoPorUsuarioId { get; set; } = string.Empty;
    [BsonElement("solicitadoEnUtc")] public DateTime SolicitadoEnUtc { get; set; }
    [BsonElement("completadoEnUtc")] public DateTime? CompletadoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class ArchivoExportacionFinancieraDocumento
{
    [BsonId] public string ExportacionId { get; set; } = string.Empty;
    [BsonElement("nombreArchivo")] public string NombreArchivo { get; set; } = string.Empty;
    [BsonElement("contentType")] public string ContentType { get; set; } = string.Empty;
    [BsonElement("contenidoBytes")] public byte[] ContenidoBytes { get; set; } = [];
    [BsonElement("creadoEnUtc")] public DateTime CreadoEnUtc { get; set; }
}

[BsonIgnoreExtraElements]
public sealed class InboxEstadoFinancieroDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("consumidor")] public string Consumidor { get; set; } = string.Empty;
    [BsonElement("eventId")] public string EventId { get; set; } = string.Empty;
    [BsonElement("eventType")] public string EventType { get; set; } = string.Empty;
    [BsonElement("procesadoEnUtc")] public DateTime ProcesadoEnUtc { get; set; }
}
