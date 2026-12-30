using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;

// Documentos BSON del modelo de lectura reportes_impacto (RF-33, HU-33.1, ADR-07).
// Todos los identificadores se guardan como texto; los montos usan Decimal128.
// Por privacidad por diseño (R36/A6), ningún documento persiste ingresos ni composición familiar.

[BsonIgnoreExtraElements]
public sealed class PeriodoImpactoDocumento
{
    [BsonId] public string CodigoPeriodo { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class AporteImpactoDocumento
{
    [BsonId] public string AporteId { get; set; } = string.Empty;
    [BsonElement("donanteId")] public string DonanteId { get; set; } = string.Empty;
    [BsonElement("nombreDonante")] public string NombreDonante { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("nombrePrograma")] public string NombrePrograma { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;

    [BsonElement("montoAportado")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal MontoAportado { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class BecarioImpactoDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("becarioId")] public string BecarioId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("nombreCompleto")] public string NombreCompleto { get; set; } = string.Empty;
    [BsonElement("cedula")] public string Cedula { get; set; } = string.Empty;
    [BsonElement("universidad")] public string Universidad { get; set; } = string.Empty;
    [BsonElement("carrera")] public string Carrera { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class DesembolsoImpactoDocumento
{
    [BsonId] public string PagoId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;

    [BsonElement("monto")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Monto { get; set; }

    [BsonElement("moneda")] public string Moneda { get; set; } = string.Empty;
    [BsonElement("estado")] public string Estado { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class ReporteAcademicoImpactoDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("becarioId")] public string BecarioId { get; set; } = string.Empty;
    [BsonElement("programaId")] public string ProgramaId { get; set; } = string.Empty;
    [BsonElement("codigoPeriodo")] public string CodigoPeriodo { get; set; } = string.Empty;

    [BsonElement("promedio")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Promedio { get; set; }

    [BsonElement("materiasAprobadas")] public int MateriasAprobadas { get; set; }
    [BsonElement("materiasReprobadas")] public int MateriasReprobadas { get; set; }
    [BsonElement("origen")] public string Origen { get; set; } = string.Empty;
}

[BsonIgnoreExtraElements]
public sealed class InboxImpactoDocumento
{
    [BsonId] public string Id { get; set; } = string.Empty;
    [BsonElement("consumidor")] public string Consumidor { get; set; } = string.Empty;
    [BsonElement("eventId")] public string EventId { get; set; } = string.Empty;
    [BsonElement("eventType")] public string EventType { get; set; } = string.Empty;
    [BsonElement("procesadoEnUtc")] public DateTime ProcesadoEnUtc { get; set; }
}
