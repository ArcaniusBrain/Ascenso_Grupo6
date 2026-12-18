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
/// Periodo registrado en el calendario académico (HU-38.1). S6 lo proyecta para saber qué periodos existen,
/// incluidos los anteriores al actual, en el reporte institucional (HU-34.1 FA-4).
/// </summary>
public sealed record PeriodoAbiertoV1(
    Guid CalendarioId,
    string CodigoPeriodo,
    DateTimeOffset AbiertoEnUtc);
