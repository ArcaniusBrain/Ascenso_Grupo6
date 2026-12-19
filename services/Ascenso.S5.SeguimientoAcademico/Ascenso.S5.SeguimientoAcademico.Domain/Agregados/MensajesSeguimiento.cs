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

    /// <summary>HU-25.1 FA-3 / Escenario 5: evaluación con alguna condición de permanencia sin marcar.</summary>
    public const string CondicionSinMarcar = "Indica si se cumple cada condición de permanencia.";

    /// <summary>HU-25.1 FA-2 / Escenario 9; en la evaluación es una extensión provisional (design.md §6).</summary>
    public const string ProgramaSinCondiciones = "Este programa no tiene condiciones de permanencia definidas.";

    /// <summary>HU-25.1 Escenario 6: lista de pendientes de evaluación vacía.</summary>
    public const string SinReportesPendientes = "No hay reportes académicos pendientes de evaluar.";

    public const string CondicionesDesactualizadas =
        "Las condiciones de permanencia del programa cambiaron. Vuelve a abrir el reporte.";

    public const string CondicionDuplicada = "Cada condición de permanencia se marca una sola vez.";

    public const string EvaluacionYaRegistrada = "El reporte académico ya fue evaluado.";

    public const string ReporteNoEncontrado = "No se encontró el reporte académico indicado.";

    /// <summary>HU-25.2 FA-1 / Escenario 3 (literal).</summary>
    public const string SiguientePasoObligatorio = "Indica el siguiente paso para el becario.";

    public const string ConsecuenciaSinIncumplimiento =
        "Solo se registra una consecuencia sobre una evaluación con resultado \"No cumple\".";

    /// <summary>
    /// HU-25.2 Escenario 9 / FA-5: la beca revocada no se reactiva. Texto técnico; la HU describe qué se indica,
    /// pero no fija el literal (design.md §7).
    /// </summary>
    public const string BecaRevocadaNoSeReactiva = "Tu beca no puede reactivarse. Para continuar, debes postular de nuevo.";

    /// <summary>HU-24.2 FA-1 / Escenario 2 (literal); HU-24.3 FA-1 remite a la misma regla.</summary>
    public const string ConvenioSinIntercambio =
        "El convenio con esta universidad no incluye intercambio de datos académicos.";

    /// <summary>HU-24.3 FA-2. El mismo texto para un código desconocido, para no revelar becarios de otra universidad.</summary>
    public const string CodigoEstudianteDesconocido =
        "El código de estudiante no corresponde a un becario de esta universidad.";

    public const string CodigoEstudianteObligatorio = "Indica el código de estudiante.";

    public const string CodigoEstudianteEnUso = "Ese código de estudiante ya está asignado a otro becario de la universidad.";

    /// <summary>HU-24.3 FA-5 / Escenario 7.</summary>
    public const string ReporteApiYaRegistrado = "La universidad ya envió por API el reporte de este becario para ese periodo.";

    public const string EstadoMatriculaDemasiadoLargo = "El estado de matrícula no puede superar los 200 caracteres.";

    public const string LoteInvalido = "El envío debe indicar su identificador, el periodo académico y al menos un reporte.";

    public const string LoteReutilizado = "Ese identificador de envío ya se usó con un contenido distinto.";

    public const string LoteNoEncontrado = "No se encontró el envío indicado.";

    public const string UniversidadNoAutorizada = "La credencial no permite operar en nombre de esa universidad.";

    /// <summary>HU-25.2 Escenario 5: el becario cumple. Texto técnico (design.md §7).</summary>
    public static string CumplePermanencia(string codigoPeriodo) =>
        $"Cumples las condiciones de permanencia del periodo {codigoPeriodo}.";

    /// <summary>HU-24.1 Escenario 3: alerta de entrega tardía para el coordinador del programa.</summary>
    public static string AlertaEntregaTardia(string nombreBecario, string codigoPeriodo) =>
        $"Reporte académico de {nombreBecario} entregado tarde ({codigoPeriodo})";

    /// <summary>ADR-29 §4: aviso de un estado de matrícula que no se pudo clasificar.</summary>
    public static string AlertaMatriculaNoReconocida(string nombreBecario, string codigoPeriodo, string textoOriginal) =>
        $"Estado de matrícula no reconocido en el reporte de {nombreBecario} ({codigoPeriodo}): \"{textoOriginal}\"";
}
