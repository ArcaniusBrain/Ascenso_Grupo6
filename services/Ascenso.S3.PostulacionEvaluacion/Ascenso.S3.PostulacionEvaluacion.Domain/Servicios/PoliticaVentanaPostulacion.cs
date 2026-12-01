using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;

/// <summary>
/// Resultado de la evaluación de ventana de postulación para un ciclo y una universidad (HU-02.2).
/// </summary>
public sealed record ResultadoVentanaPostulacion(
    bool AdmitePostulaciones,
    string CodigoEstado,
    string? Mensaje,
    bool InscripcionesUniversidadIniciadas);

/// <summary>
/// Servicio de dominio puro que evalúa en una única regla:
/// 1) publicación del ciclo,
/// 2) ventana común en UTC-4 (apertura desde 00:00, cierre inclusive hasta las 23:59, R20),
/// 3) cierre de disponibilidades por fecha de inicio de inscripciones de la universidad desde las 00:00 UTC-4 (C4, C15, C16).
/// </summary>
public static class PoliticaVentanaPostulacion
{
    private static readonly string[] MesesEspanol =
    [
        "enero",
        "febrero",
        "marzo",
        "abril",
        "mayo",
        "junio",
        "julio",
        "agosto",
        "septiembre",
        "octubre",
        "noviembre",
        "diciembre"
    ];

    public static ResultadoVentanaPostulacion Evaluar(
        CicloPostulacion ciclo,
        DateOnly? inicioInscripcionesUniversidad,
        IRelojNegocio reloj)
    {
        ArgumentNullException.ThrowIfNull(ciclo);
        ArgumentNullException.ThrowIfNull(reloj);

        if (!ciclo.Publicado)
        {
            return new ResultadoVentanaPostulacion(
                AdmitePostulaciones: false,
                CodigoEstado: "CICLO_NO_PUBLICADO",
                Mensaje: "La convocatoria aún no ha sido publicada.",
                InscripcionesUniversidadIniciadas: false);
        }

        var ahoraCaracas = reloj.AhoraCaracas;

        var inicioApertura = RelojSistemaCaracas.InicioDeDiaCaracas(ciclo.FechaApertura);
        if (ahoraCaracas < inicioApertura)
        {
            return new ResultadoVentanaPostulacion(
                AdmitePostulaciones: false,
                CodigoEstado: "VENTANA_NO_ABIERTA",
                Mensaje: $"Esta convocatoria abre el {FormatearFechaEspanol(ciclo.FechaApertura)}. Aún no puedes postular.",
                InscripcionesUniversidadIniciadas: false);
        }

        // El día de cierre se incluye completo hasta las 23:59:59.9999999 UTC-4 (R20);
        // se rechaza a partir de las 00:00:00 UTC-4 del día siguiente.
        var inicioDiaSiguienteAlCierre = RelojSistemaCaracas.InicioDeDiaCaracas(ciclo.FechaCierre.AddDays(1));
        if (ahoraCaracas >= inicioDiaSiguienteAlCierre)
        {
            return new ResultadoVentanaPostulacion(
                AdmitePostulaciones: false,
                CodigoEstado: "VENTANA_CERRADA",
                Mensaje: $"Esta convocatoria cerró el {FormatearFechaEspanol(ciclo.FechaCierre)}. Ya no se aceptan postulaciones.",
                InscripcionesUniversidadIniciadas: false);
        }

        // C15: el día de inicio de inscripciones de la universidad cierra sus disponibilidades desde las 00:00 UTC-4.
        // C16: si la universidad no tiene fecha registrada (null), las inscripciones no han iniciado y aplica la ventana común.
        if (inicioInscripcionesUniversidad.HasValue)
        {
            var inicioInscripcionesCaracas = RelojSistemaCaracas.InicioDeDiaCaracas(inicioInscripcionesUniversidad.Value);
            if (ahoraCaracas >= inicioInscripcionesCaracas)
            {
                return new ResultadoVentanaPostulacion(
                    AdmitePostulaciones: false,
                    CodigoEstado: "UNIVERSIDAD_INSCRIPCIONES_INICIADAS",
                    Mensaje: $"Las disponibilidades de tu universidad cerraron el {FormatearFechaEspanol(inicioInscripcionesUniversidad.Value)} al iniciar sus inscripciones.",
                    InscripcionesUniversidadIniciadas: true);
            }
        }

        return new ResultadoVentanaPostulacion(
            AdmitePostulaciones: true,
            CodigoEstado: "ABIERTA",
            Mensaje: null,
            InscripcionesUniversidadIniciadas: false);
    }

    public static string FormatearFechaEspanol(DateOnly fecha)
        => $"{fecha.Day} de {MesesEspanol[fecha.Month - 1]} de {fecha.Year}";
}
