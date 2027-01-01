namespace Ascenso.Contracts.Eventos;

public sealed record PeriodoMarcadoActualV1(
    Guid CalendarioId,
    string CodigoPeriodo,
    string? CodigoPeriodoAnterior);

public sealed record CostoMatriculaVigenteV1(
    Guid UniversidadId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda,
    int VersionRegistro,
    DateTimeOffset VigenteDesdeUtc);

public sealed record AporteRegistradoV1(
    Guid AporteId,
    Guid DonanteId,
    string NombreDonante,
    Guid ProgramaId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda,
    DateTimeOffset RegistradoEnUtc);

public sealed record CupoLiberadoV1(
    Guid ProgramaId,
    Guid? CicloId,
    Guid ReservaId,
    string Motivo,
    decimal MontoLiberado,
    string Moneda,
    DateTimeOffset LiberadoEnUtc);

/// <summary>
/// Configuración de compromiso del becario para un programa (RF-17, HU-17.1 -> HU-17.2).
/// Permite a S4 proyectar localmente si el programa exige compromiso y las condiciones vigentes
/// separadas de las condiciones de permanencia académica.
/// </summary>
public sealed record CompromisoRequeridoV1(
    Guid ProgramaId,
    bool ExigeCompromiso,
    string? CondicionesCompromiso,
    DateTimeOffset ActualizadoEnUtc);

/// <summary>
/// Foto completa de las condiciones de permanencia de un programa (HU-11.2), publicada por S2 cada vez que se
/// configuran. S5 la proyecta para evaluar el cumplimiento (RF-25, HU-25.1); S4 podrá usar la pausa máxima y la
/// descripción de renovación (RF-27, RF-26). <c>HorasServicio</c> es nulo cuando el programa no exige horas.
/// Los consumidores descartan una foto cuyo <c>ActualizadoEnUtc</c> sea anterior a la ya proyectada.
/// </summary>
public sealed record CondicionesPermanenciaConfiguradasV1(
    Guid ProgramaId,
    decimal PromedioMinimo,
    bool ExigeHorasServicio,
    int? HorasServicio,
    IReadOnlyList<string> ReportesExigidos,
    int DuracionMaxPausaMeses,
    string DescripcionRenovacion,
    DateTimeOffset ActualizadoEnUtc);

/// <summary>
/// Foto completa de la política de consecuencias de un programa (RF-25, HU-25.1), publicada por S2 cada vez que se
/// configura. S4 la proyecta para ofrecer y aceptar solo las consecuencias que contempla la política vigente
/// (HU-25.2 FA-3, E8). <c>Contempladas</c> usa los códigos <c>LLAMADO_ATENCION</c>, <c>SUSPENSION</c> y
/// <c>REVOCACION</c>. Los consumidores descartan una foto con <c>ActualizadoEnUtc</c> anterior a la proyectada.
/// </summary>
public sealed record PoliticaConsecuenciasConfiguradaV1(
    Guid ProgramaId,
    IReadOnlyList<string> Contempladas,
    string Descripcion,
    DateTimeOffset ActualizadoEnUtc);

/// <summary>
/// Periodo registrado en el calendario académico (HU-38.1). S6 lo proyecta para saber qué periodos existen,
/// incluidos los anteriores al actual, en el reporte institucional (HU-34.1 FA-4).
/// </summary>
public sealed record PeriodoAbiertoV1(
    Guid CalendarioId,
    string CodigoPeriodo,
    DateTimeOffset AbiertoEnUtc);

/// <summary>
/// Convenio vigente de una universidad aliada (RF-14, HU-14.1), publicado por S2 al registrarla o actualizarla. S5 lo
/// proyecta para habilitar el envío de reportes por API (RF-24, HU-24.3). <c>ViaDatosAcademicos</c> es <c>API</c> o
/// <c>MANUAL</c>. No lleva los términos ni el contacto designado. Los consumidores descartan una foto con
/// <c>ActualizadoEnUtc</c> anterior a la ya proyectada.
/// </summary>
public sealed record ConvenioUniversidadActualizadoV1(
    Guid UniversidadId,
    string Nombre,
    string ViaDatosAcademicos,
    DateTimeOffset ActualizadoEnUtc);

/// <summary>
/// Foto base de un programa de becas publicada por S2 al crearlo o editar su configuración base (RF-11).
/// Permite a S4 (<c>s4_becas.referencia_programas</c>) y otros consumidores mantener sincronizados nombre, alcance,
/// modalidad de pago, monto por periodo y vigencia sin consultar el esquema de S2.
/// </summary>
public sealed record ProgramaActualizadoV1(
    Guid ProgramaId,
    string Nombre,
    string Alcance,
    string ModalidadPago,
    decimal MontoPorPeriodo,
    string Moneda,
    int DuracionPeriodos,
    int CupoBecarios,
    string PeriodoInicio,
    bool PermiteAcumulacion,
    int Version,
    DateTimeOffset ActualizadoEnUtc);
