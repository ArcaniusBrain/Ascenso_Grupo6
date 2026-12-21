using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

// Contratos HTTP de entrada de S6 en el espacio de nombres global para preservar
// compatibilidad directa con las pruebas de integración existentes.
public sealed record RegistrarConsentimientoRequest(
    Guid DonanteId,
    bool AceptaPresentacionIndividual,
    Guid? BecarioId = null);

public sealed record SolicitarReporteImpactoRequest(
    Guid DonanteId,
    string? CodigoPeriodo);

/// <summary>Cuerpo de la solicitud del reporte consolidado institucional (RF-34 · HU-34.1).</summary>
public sealed record SolicitarReporteInstitucionalRequest(
    TipoDesglose Desglose = TipoDesglose.NINGUNO,
    string? Valor = null);

/// <summary>Cuerpo de la solicitud de exportación del estado financiero (RF-23 · HU-23.1).</summary>
public sealed record SolicitarExportacionFinancieraRequest(
    Guid? SnapshotId = null,
    string? Formato = null);

/// <summary>Cuerpo de la solicitud de exportación para auditorías externas (RF-36 · HU-36.1).</summary>
public sealed record SolicitarExportacionAuditoriaRequest(
    string? Tipo = null,
    string? ProgramaId = null,
    string? Formato = null);
