using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;

/// <summary>Tipo de exportación de auditoría soportado (RF-36, HU-36.1).</summary>
public enum TipoExportacionAuditoria
{
    USO_FONDOS = 1,
    REGISTRO_DECISIONES = 2
}

/// <summary>Formato soportado para la exportación de auditoría (RF-36, HU-36.1, provisional Anexo B #1).</summary>
public enum FormatoExportacionAuditoria
{
    CSV = 1,
    JSON = 2
}

/// <summary>Entrada de desembolso proveniente de las proyecciones de lectura antes de sanitización.</summary>
public sealed record DesembolsoAuditoriaEntrada(
    Guid ProgramaId,
    Guid BecaId,
    Guid? DesembolsoId,
    Guid PagoId,
    DateOnly? FechaPago,
    decimal Monto,
    string Moneda,
    string? Metodo,
    string? Destinatario,
    string Estado,
    string? CodigoPeriodo);

/// <summary>
/// Desembolso sanitizado para exportación de auditoría. Excluye cédula, datos socioeconómicos y cuentas bancarias.
/// </summary>
public sealed record DesembolsoAuditoriaSanitizado(
    Guid ProgramaId,
    Guid BecaId,
    Guid? DesembolsoId,
    Guid PagoId,
    DateOnly? FechaPago,
    decimal Monto,
    string Moneda,
    string Metodo,
    string Destinatario,
    string Estado,
    string? CodigoPeriodo);

/// <summary>
/// Resumen financiero y desembolsos de un programa para exportación de auditoría (<c>USO_FONDOS</c>, HU-36.1).
/// Reutiliza las cifras calculadas por <see cref="CalculadoraEstadoFinanciero"/> (HU-23.1).
/// </summary>
public sealed record UsoFondosProgramaAuditoria(
    Guid ProgramaId,
    string Moneda,
    decimal PresupuestoTotal,
    decimal Comprometido,
    decimal ComprometidoBecas,
    decimal ComprometidoOfertasPendientes,
    decimal ComprometidoRenovacionesPendientes,
    decimal Desembolsado,
    decimal Disponible,
    DesgloseBecasEstado DesgloseBecas,
    bool SinDesembolsosRegistrados,
    string? MensajeDesembolsos,
    IReadOnlyList<DesembolsoAuditoriaSanitizado> Desembolsos);

/// <summary>
/// Entrada de decisión proyectada para auditoría. No incluye <c>PropietarioUsuarioId</c> ni <c>DatosResumenJson</c> crudo.
/// </summary>
public sealed record DecisionAuditoriaEntrada(
    Guid RegistroDecisionId,
    string TipoDecision,
    string TipoSujeto,
    string SujetoId,
    Guid? ProgramaId,
    Guid? ActorUsuarioId,
    string ActorRol,
    bool ActorEsSistema,
    DateTimeOffset OcurridoEnUtc,
    string Justificacion,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string ServicioOrigen);

/// <summary>
/// Decisión sanitizada bajo lista blanca estricta para exportación de auditoría (<c>REGISTRO_DECISIONES</c>, HU-36.1).
/// </summary>
public sealed record DecisionAuditoriaSanitizada(
    Guid RegistroDecisionId,
    string TipoDecision,
    string TipoSujeto,
    string SujetoId,
    Guid? ProgramaId,
    string Actor,
    string ActorRol,
    bool ActorEsSistema,
    DateTimeOffset OcurridoEnUtc,
    string Justificacion,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string ServicioOrigen);

/// <summary>Carga útil sanitizada lista para serialización en CSV o JSON.</summary>
public sealed record ExportacionAuditoriaContenido(
    TipoExportacionAuditoria Tipo,
    Guid? ProgramaId,
    DateTimeOffset GeneradoEnUtc,
    IReadOnlyList<UsoFondosProgramaAuditoria> Programas,
    IReadOnlyList<DecisionAuditoriaSanitizada> Decisiones);
