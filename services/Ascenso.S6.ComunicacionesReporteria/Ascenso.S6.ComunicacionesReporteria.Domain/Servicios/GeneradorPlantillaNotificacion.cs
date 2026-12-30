using System.Globalization;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Generador de plantillas de contenido mínimo para notificaciones y recordatorios en español
/// (HU-29.1, HU-29.2, HU-30.1, R20, R26).
/// Nunca incluye PII socioeconómica (ingresos, composición familiar, cédula) ni justificaciones internas.
/// </summary>
public static class GeneradorPlantillaNotificacion
{
    public static PlantillaNotificacion AsignacionComite(string programa, string periodo, Guid postulacion) =>
        new($"Asignación de evaluación · {programa} {periodo}",
            $"Se te asignó la postulación {postulacion} del programa {programa} {periodo}. " +
            "Inicia sesión en ASCENSO y consulta Mis evaluaciones.");

    public const string MensajeSinAccion = "No se requiere ninguna acción.";

    public static string FormatearFechaLimiteUtc4(DateOnly fechaLimiteUtc4) =>
        $"hasta las 23:59 (UTC-4) del {fechaLimiteUtc4.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";

    public static string FormatearFechaLimiteUtc4(DateTimeOffset fechaLimite)
    {
        var fechaCaracas = DateOnly.FromDateTime(RelojSistemaCaracas.ConvertirACaracas(fechaLimite).DateTime);
        return FormatearFechaLimiteUtc4(fechaCaracas);
    }

    public static PlantillaNotificacion GenerarBienvenidaUsuario(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        var cuerpo = $"{saludo}Tu cuenta en la plataforma ASCENSO ha sido registrada correctamente. {MensajeSinAccion}";
        return new PlantillaNotificacion("Bienvenido a ASCENSO", cuerpo);
    }

    public static PlantillaNotificacion GenerarPostulacionRecibida(
        string? nombreDestinatario,
        string nombrePrograma)
    {
        var programa = string.IsNullOrWhiteSpace(nombrePrograma) ? "tu programa" : nombrePrograma.Trim();
        var saludo = ConstruirSaludo(nombreDestinatario);
        var asunto = $"Postulación recibida — {programa}";
        var cuerpo = $"{saludo}Confirmamos que recibimos tu postulación al programa \"{programa}\". {MensajeSinAccion}";
        return new PlantillaNotificacion(asunto, cuerpo);
    }

    public static PlantillaNotificacion GenerarOfertaEmitida(
        string? nombreDestinatario,
        string? nombrePrograma,
        Guid ofertaId,
        DateOnly fechaLimiteUtc4,
        string? urlBase = null)
    {
        if (ofertaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica la oferta para generar la notificación.", "OFERTA_INVALIDA");
        }

        var rutaRelativa = $"/ofertas/{ofertaId}";
        var enlace = string.IsNullOrWhiteSpace(urlBase)
            ? rutaRelativa
            : $"{urlBase.TrimEnd('/')}{rutaRelativa}";
        var saludo = ConstruirSaludo(nombreDestinatario);
        var sufijoPrograma = string.IsNullOrWhiteSpace(nombrePrograma) ? string.Empty : $" para \"{nombrePrograma.Trim()}\"";
        var plazoTexto = FormatearFechaLimiteUtc4(fechaLimiteUtc4);
        var asunto = "Tienes una oferta de beca disponible";
        var cuerpo = $"{saludo}Tienes una oferta de beca{sufijoPrograma}. " +
                     $"Debes aceptarla o rechazarla {plazoTexto}. " +
                     $"Accede directamente en: {enlace}";

        return new PlantillaNotificacion(asunto, cuerpo, enlace);
    }

    public static PlantillaNotificacion GenerarOfertaAceptada(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        return new PlantillaNotificacion(
            "Oferta de beca aceptada",
            $"{saludo}Confirmamos que aceptaste tu oferta de beca. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarOfertaRechazada(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        return new PlantillaNotificacion(
            "Rechazo de oferta registrado",
            $"{saludo}Registramos el rechazo de tu oferta de beca. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarOfertaExpirada(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        return new PlantillaNotificacion(
            "Tu oferta de beca ha expirado",
            $"{saludo}El plazo para responder tu oferta de beca venció y la oferta fue marcada como expirada. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarBecaActivada(string? nombreDestinatario, string? nombrePrograma = null)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        var programa = string.IsNullOrWhiteSpace(nombrePrograma) ? string.Empty : $" en \"{nombrePrograma.Trim()}\"";
        return new PlantillaNotificacion(
            "Tu beca está activa",
            $"{saludo}Tu beca{programa} ha quedado activa. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarDesembolsoConfirmado(
        string? nombreDestinatario,
        decimal monto,
        string? moneda = null)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        var montoTexto = monto.ToString("0.##", CultureInfo.InvariantCulture);
        var unidad = string.IsNullOrWhiteSpace(moneda) ? string.Empty : $" {moneda.Trim()}";
        return new PlantillaNotificacion(
            "Desembolso confirmado de tu beca",
            $"{saludo}Se confirmó un desembolso de {montoTexto}{unidad} correspondiente a tu beca. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarBecaSuspendida(
        string? nombreDestinatario,
        string motivo,
        string accionRequerida,
        DateOnly? fechaRevisionUtc4 = null)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? "Motivo registrado en tu expediente" : motivo.Trim();
        var accionLimpia = string.IsNullOrWhiteSpace(accionRequerida) ? "Regulariza tu situación con el programa" : accionRequerida.Trim();
        var sufijoRevision = fechaRevisionUtc4.HasValue
            ? $" Fecha de revisión: {FormatearFechaLimiteUtc4(fechaRevisionUtc4.Value)}."
            : string.Empty;

        var cuerpo = $"{saludo}Tu beca se encuentra en estado Suspendida. " +
                     $"Motivo: {motivoLimpio}. " +
                     $"Acción requerida: {accionLimpia}.{sufijoRevision}";

        return new PlantillaNotificacion("Tu beca ha sido suspendida", cuerpo);
    }

    public static PlantillaNotificacion GenerarBecaRevocada(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        return new PlantillaNotificacion(
            "Tu beca ha sido revocada",
            $"{saludo}Tu beca ha pasado a estado Revocada. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarConsecuenciaPermanencia(
        string? nombreDestinatario,
        string consecuencia,
        string? siguientePaso)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        var detalleConsecuencia = string.IsNullOrWhiteSpace(consecuencia) ? "Actualización de permanencia" : consecuencia.Trim();
        var accion = string.IsNullOrWhiteSpace(siguientePaso) ? MensajeSinAccion : siguientePaso.Trim();
        return new PlantillaNotificacion(
            "Resultado de evaluación de permanencia",
            $"{saludo}Se registró el siguiente resultado de permanencia en tu beca: {detalleConsecuencia}. {accion}");
    }

    public static PlantillaNotificacion GenerarRenovacionAprobada(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        return new PlantillaNotificacion(
            "Renovación de beca aprobada",
            $"{saludo}Tu solicitud de renovación de beca ha sido aprobada. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarRenovacionRechazada(string? nombreDestinatario)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        return new PlantillaNotificacion(
            "Renovación de beca rechazada",
            $"{saludo}Tu solicitud de renovación de beca no fue aprobada. {MensajeSinAccion}");
    }

    public static PlantillaNotificacion GenerarResultadoEvaluacionCiclo(
        string? nombreDestinatario,
        string nombreCiclo,
        string resultado,
        string? accionEsperada = null)
    {
        var saludo = ConstruirSaludo(nombreDestinatario);
        var ciclo = string.IsNullOrWhiteSpace(nombreCiclo) ? "tu convocatoria" : nombreCiclo.Trim();
        var detalleResultado = string.IsNullOrWhiteSpace(resultado) ? "Evaluación completada" : resultado.Trim();
        var accion = string.IsNullOrWhiteSpace(accionEsperada) ? MensajeSinAccion : accionEsperada.Trim();
        return new PlantillaNotificacion(
            $"Resultado de evaluación — {ciclo}",
            $"{saludo}El resultado de tu evaluación en el ciclo \"{ciclo}\" es: {detalleResultado}. {accion}");
    }

    public static PlantillaNotificacion GenerarAvisoRevisionSuspensionCoordinador(
        Guid becaId,
        string? nombrePrograma,
        DateOnly? fechaRevisionUtc4 = null)
    {
        var programa = string.IsNullOrWhiteSpace(nombrePrograma) ? "tu programa" : nombrePrograma.Trim();
        var sufijoFecha = fechaRevisionUtc4.HasValue
            ? $" ({FormatearFechaLimiteUtc4(fechaRevisionUtc4.Value)})"
            : string.Empty;
        return new PlantillaNotificacion(
            $"Revisión de suspensión pendiente — {programa}",
            $"Se alcanzó la fecha de revisión de la suspensión para la beca {becaId} del programa \"{programa}\"{sufijoFecha}. " +
            "Revisa el caso para decidir si se reactiva o revoca la beca.");
    }

    public static PlantillaNotificacion GenerarAvisoReporteTardioCoordinador(
        Guid becaId,
        string? nombrePrograma,
        string? periodo = null)
    {
        var programa = string.IsNullOrWhiteSpace(nombrePrograma) ? "tu programa" : nombrePrograma.Trim();
        var sufijoPeriodo = string.IsNullOrWhiteSpace(periodo) ? string.Empty : $" del periodo {periodo.Trim()}";
        return new PlantillaNotificacion(
            $"Reporte académico tardío — {programa}",
            $"Se registró un reporte académico fuera de plazo{sufijoPeriodo} para la beca {becaId} del programa \"{programa}\". " +
            "Revisa el reporte en la plataforma.");
    }

    public static PlantillaNotificacion GenerarAvisoRenovacionSolicitadaCoordinador(
        Guid becaId,
        string? nombrePrograma)
    {
        var programa = string.IsNullOrWhiteSpace(nombrePrograma) ? "tu programa" : nombrePrograma.Trim();
        return new PlantillaNotificacion(
            $"Nueva solicitud de renovación — {programa}",
            $"Se recibió una nueva solicitud de renovación para la beca {becaId} del programa \"{programa}\". " +
            "Revisa la solicitud en la plataforma.");
    }

    public static PlantillaNotificacion GenerarRecordatorio(
        TipoPlazoRecordatorio tipoPlazo,
        string nombrePlazo,
        DateOnly fechaLimiteUtc4,
        int diasRestantes)
    {
        var plazoLimpio = string.IsNullOrWhiteSpace(nombrePlazo) ? "Plazo pendiente" : nombrePlazo.Trim();
        var fechaTexto = FormatearFechaLimiteUtc4(fechaLimiteUtc4);
        var accion = tipoPlazo switch
        {
            TipoPlazoRecordatorio.CIERRE_EVALUACION => "Consultar Mis evaluaciones en ASCENSO",
            TipoPlazoRecordatorio.REPORTE_ACADEMICO => "Entregar tu reporte académico",
            TipoPlazoRecordatorio.VENTANA_RENOVACION => "Solicitar tu renovación",
            TipoPlazoRecordatorio.DOCUMENTO_RECHAZADO => "Volver a subir el documento rechazado",
            _ => throw new ExcepcionDeDominio("Tipo de plazo de recordatorio no soportado.", "TIPO_PLAZO_INVALIDO")
        };

        var prefijoDias = diasRestantes == 1 ? "Falta 1 día" : $"Faltan {diasRestantes} días";
        var asunto = $"Recordatorio: {plazoLimpio}";
        var cuerpo = $"{prefijoDias} para el vencimiento de \"{plazoLimpio}\". " +
                     $"Fecha límite: {fechaTexto}. " +
                     $"Acción esperada: {accion}.";

        return new PlantillaNotificacion(asunto, cuerpo);
    }

    private static string ConstruirSaludo(string? nombreDestinatario) =>
        string.IsNullOrWhiteSpace(nombreDestinatario) ? string.Empty : $"Hola {nombreDestinatario.Trim()}, ";
}

/// <summary>
/// Verifica que una plantilla generada no exponga datos socioeconómicos ni justificaciones internas prohibidas.
/// </summary>
public static class PoliticaPrivacidadNotificacion
{
    public static bool ContieneDatosProhibidos(
        PlantillaNotificacion plantilla,
        IEnumerable<string>? datosProhibidos)
    {
        if (datosProhibidos is null)
        {
            return false;
        }

        foreach (var dato in datosProhibidos)
        {
            if (string.IsNullOrWhiteSpace(dato))
            {
                continue;
            }

            if (plantilla.Asunto.Contains(dato, StringComparison.OrdinalIgnoreCase)
                || plantilla.Cuerpo.Contains(dato, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
