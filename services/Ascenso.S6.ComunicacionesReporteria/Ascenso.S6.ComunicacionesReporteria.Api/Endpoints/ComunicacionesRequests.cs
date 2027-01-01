using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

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

/// <summary>Actualización de canales de notificación por programa (RF-29 · HU-29.1).</summary>
public sealed record ActualizarCanalesNotificacionRequest(
    bool IncluirCorreo,
    IReadOnlyCollection<CanalNotificacionTipo>? CanalesAdicionales = null);

/// <summary>Actualización de días de anticipación para recordatorios por programa (RF-30 · HU-30.1).</summary>
public sealed record ActualizarRecordatoriosProgramaRequest(
    IReadOnlyCollection<int>? DiasAnticipacion = null);

/// <summary>Disparo de envío masivo por ciclo en segundo plano (RF-29 · HU-29.2).</summary>
public sealed record IniciarEnvioMasivoCicloRequest(
    Guid ProgramaId,
    Guid CicloId,
    string NombreCiclo,
    string Hito,
    IReadOnlyList<DestinatarioEnvioMasivoDto>? Destinatarios = null,
    Guid? LoteId = null);

/// <summary>Solicitud de reintento selectivo de envíos fallidos de un lote (RF-29 · HU-29.2).</summary>
public sealed record ReintentarEnviosFallidosRequest(Guid ProgramaId);

/// <summary>Registro de una consulta por postulante o becario con sujeto opcional (RF-32 · HU-32.1, R44).</summary>
public sealed record RegistrarConsultaRequest(
    string Asunto,
    string Mensaje,
    SujetoConsultaDto? Sujeto = null,
    Guid? ProgramaId = null);

/// <summary>Registro de respuesta del coordinador a una consulta (RF-32 · HU-32.2).</summary>
public sealed record ResponderConsultaRequest(
    string Texto,
    int? VersionEsperada = null);

/// <summary>Cierre de una consulta por el coordinador del programa (RF-32 · HU-32.2).</summary>
public sealed record CerrarConsultaRequest(int? VersionEsperada = null);
