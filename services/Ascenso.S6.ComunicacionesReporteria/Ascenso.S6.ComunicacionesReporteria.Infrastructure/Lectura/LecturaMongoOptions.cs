namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura;

/// <summary>
/// Opciones de la base de lectura CQRS de S6 en MongoDB (ADR-07, DDD D-14).
/// Las proyecciones nuevas de S6 (RF-28, RF-34) leen y escriben aquí; ninguna regla de cupo,
/// presupuesto o doble beneficio se decide con esta base.
/// Sin <see cref="ConnectionString"/> el cliente no se registra (pruebas y arranque sin MongoDB).
/// </summary>
public sealed class LecturaMongoOptions
{
    public const string SectionName = "LecturaMongo";
    public const string BaseDatosPorDefecto = "ascenso_lectura";

    public string ConnectionString { get; set; } = string.Empty;

    public string Database { get; set; } = BaseDatosPorDefecto;

    public bool EstaHabilitado => !string.IsNullOrWhiteSpace(ConnectionString);
}
