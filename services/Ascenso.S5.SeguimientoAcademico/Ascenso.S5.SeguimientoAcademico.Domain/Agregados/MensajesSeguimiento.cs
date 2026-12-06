namespace Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

/// <summary>
/// Mensajes de negocio de S5. Los literales marcados con su HU se copian tal cual de las historias de usuario;
/// los demás son mensajes técnicos que las HU no fijan (design.md §5).
/// </summary>
public static class MensajesSeguimiento
{
    /// <summary>HU-24.1 FA-1 / Escenario 2 y HU-24.2 FA-2 / Escenario 6.</summary>
    public const string DatosIncompletos =
        "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.";

    public const string MateriasNegativas = "Las materias aprobadas y reprobadas no pueden ser negativas.";

    public const string PeriodoNoRegistrado = "El periodo académico no está registrado.";

    public const string PlazoYaRegistrado =
        "El programa ya tiene una fecha límite de reportes registrada para ese periodo.";

    public const string PlazoNoEncontrado =
        "El programa no tiene una fecha límite de reportes registrada para ese periodo.";

    public const string BecaNoEncontrada = "No se encontró la beca indicada.";

    /// <summary>HU-24.1 Escenario 3: alerta de entrega tardía para el coordinador del programa.</summary>
    public static string AlertaEntregaTardia(string nombreBecario, string codigoPeriodo) =>
        $"Reporte académico de {nombreBecario} entregado tarde ({codigoPeriodo})";
}
