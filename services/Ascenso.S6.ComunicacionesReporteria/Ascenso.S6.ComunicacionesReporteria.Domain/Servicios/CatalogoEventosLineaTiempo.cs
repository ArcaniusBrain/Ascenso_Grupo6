using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Resultado de clasificar una decisión registrada para la línea de tiempo de una beca.
/// </summary>
public sealed record ClasificacionEventoLineaTiempo(Guid BecaId, CategoriaEventoLineaTiempo Categoria);

/// <summary>
/// Catálogo de tipos de la línea de tiempo (RF-28, HU-28.1; decisión 2 de consultar-linea-tiempo-beca).
/// Entran todas las decisiones cuyo sujeto es la beca y la aceptación de la oferta con becaId,
/// que se muestra como otorgamiento. Un tipo desconocido con sujeto BECA se conserva como OTRO.
/// </summary>
public static class CatalogoEventosLineaTiempo
{
    public const string TipoSujetoBeca = "BECA";
    public const string TipoOfertaAceptada = "OFERTA_ACEPTADA";

    private static readonly IReadOnlyDictionary<string, CategoriaEventoLineaTiempo> Categorias =
        new Dictionary<string, CategoriaEventoLineaTiempo>(StringComparer.Ordinal)
        {
            [TipoOfertaAceptada] = CategoriaEventoLineaTiempo.OTORGAMIENTO,
            ["COMPROMISO_FIRMADO"] = CategoriaEventoLineaTiempo.COMPROMISO,
            ["ACTIVACION"] = CategoriaEventoLineaTiempo.CAMBIO_ESTADO,
            ["REANUDACION"] = CategoriaEventoLineaTiempo.CAMBIO_ESTADO,
            ["REACTIVACION"] = CategoriaEventoLineaTiempo.CAMBIO_ESTADO,
            ["SALIDA_DE_INACTIVA"] = CategoriaEventoLineaTiempo.CAMBIO_ESTADO,
            ["CONCLUSION"] = CategoriaEventoLineaTiempo.CAMBIO_ESTADO,
            ["REVOCACION"] = CategoriaEventoLineaTiempo.CAMBIO_ESTADO,
            ["SUSPENSION"] = CategoriaEventoLineaTiempo.SUSPENSION,
            ["PAUSA"] = CategoriaEventoLineaTiempo.SUSPENSION,
            ["INACTIVACION"] = CategoriaEventoLineaTiempo.INACTIVACION,
            ["PAGO_REGISTRADO"] = CategoriaEventoLineaTiempo.DESEMBOLSO,
            ["PAGO_CONFIRMADO"] = CategoriaEventoLineaTiempo.DESEMBOLSO,
            ["PAGO_FALLIDO"] = CategoriaEventoLineaTiempo.DESEMBOLSO,
            ["PAGO_DEVUELTO"] = CategoriaEventoLineaTiempo.DESEMBOLSO,
            ["REPORTE_ACADEMICO"] = CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO,
            ["CUMPLIMIENTO_EVALUADO"] = CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO,
            ["CONSECUENCIA_APLICADA"] = CategoriaEventoLineaTiempo.SEGUIMIENTO_ACADEMICO,
            ["RENOVACION_SOLICITADA"] = CategoriaEventoLineaTiempo.RENOVACION,
            ["RENOVACION_APROBADA"] = CategoriaEventoLineaTiempo.RENOVACION,
            ["RENOVACION_RECHAZADA"] = CategoriaEventoLineaTiempo.RENOVACION,
            ["EXCEPCION_RENOVACION"] = CategoriaEventoLineaTiempo.RENOVACION
        };

    private static readonly IReadOnlyDictionary<string, string> Etiquetas =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TipoOfertaAceptada] = "Otorgamiento",
            ["COMPROMISO_FIRMADO"] = "Compromiso firmado",
            ["ACTIVACION"] = "Activación",
            ["REANUDACION"] = "Reanudación",
            ["REACTIVACION"] = "Reactivación",
            ["SALIDA_DE_INACTIVA"] = "Salida de Inactiva",
            ["CONCLUSION"] = "Conclusión",
            ["REVOCACION"] = "Revocación",
            ["SUSPENSION"] = "Suspensión",
            ["PAUSA"] = "Pausa",
            ["INACTIVACION"] = "Paso a Inactiva",
            ["PAGO_REGISTRADO"] = "Desembolso registrado",
            ["PAGO_CONFIRMADO"] = "Desembolso confirmado",
            ["PAGO_FALLIDO"] = "Desembolso fallido",
            ["PAGO_DEVUELTO"] = "Desembolso devuelto",
            ["REPORTE_ACADEMICO"] = "Reporte académico",
            ["CUMPLIMIENTO_EVALUADO"] = "Evaluación de cumplimiento",
            ["CONSECUENCIA_APLICADA"] = "Consecuencia aplicada",
            ["RENOVACION_SOLICITADA"] = "Renovación solicitada",
            ["RENOVACION_APROBADA"] = "Renovación aprobada",
            ["RENOVACION_RECHAZADA"] = "Renovación rechazada",
            ["EXCEPCION_RENOVACION"] = "Excepción de renovación"
        };

    /// <summary>
    /// Clasifica una decisión registrada. Devuelve null si no pertenece a la línea de tiempo de ninguna beca
    /// (por ejemplo DATOS_PAGO_* o decisiones de postulación).
    /// </summary>
    public static ClasificacionEventoLineaTiempo? Clasificar(
        string? tipoDecision,
        string? tipoSujeto,
        string? sujetoId,
        string? datosResumenJson)
    {
        var tipo = (tipoDecision ?? string.Empty).Trim();
        if (tipo.Length == 0)
        {
            return null;
        }

        if (string.Equals(tipo, TipoOfertaAceptada, StringComparison.Ordinal))
        {
            var becaOtorgada = LeerBecaId(datosResumenJson);
            return becaOtorgada is { } id
                ? new ClasificacionEventoLineaTiempo(id, CategoriaEventoLineaTiempo.OTORGAMIENTO)
                : null;
        }

        if (!string.Equals((tipoSujeto ?? string.Empty).Trim(), TipoSujetoBeca, StringComparison.Ordinal)
            || !Guid.TryParse(sujetoId, out var becaId)
            || becaId == Guid.Empty)
        {
            return null;
        }

        var categoria = Categorias.TryGetValue(tipo, out var conocida)
            ? conocida
            : CategoriaEventoLineaTiempo.OTRO;

        return new ClasificacionEventoLineaTiempo(becaId, categoria);
    }

    /// <summary>
    /// Categoría que el catálogo da hoy a un tipo de decisión, o null si no lo conoce. La lectura la usa para corregir
    /// eventos proyectados antes de que el tipo entrara al catálogo (por ejemplo EXCEPCION_RENOVACION guardado como
    /// OTRO), sin volver a proyectarlos.
    /// </summary>
    public static CategoriaEventoLineaTiempo? CategoriaDe(string? tipoDecision) =>
        Categorias.TryGetValue((tipoDecision ?? string.Empty).Trim(), out var categoria) ? categoria : null;

    /// <summary>
    /// Nombre legible del evento; un tipo desconocido se muestra con su texto original. La pausa y la reactivación
    /// se distinguen por un dato del registro (<c>fase</c> y <c>resultado</c>, RF-27): una pausa rechazada o una
    /// verificación no favorable no deben leerse como una pausa vigente ni como una reactivación. Sin ese dato, o con
    /// un valor desconocido, se usa el nombre del tipo.
    /// </summary>
    public static string Etiqueta(string tipoDecision, string? datosResumenJson = null)
    {
        var especifica = tipoDecision switch
        {
            "PAUSA" => LeerTexto(datosResumenJson, "fase") switch
            {
                "SOLICITADA" => "Pausa solicitada",
                "APROBADA" => "Pausa aprobada",
                "RECHAZADA" => "Pausa rechazada",
                _ => null
            },
            "REACTIVACION" when LeerTexto(datosResumenJson, "resultado") == "NO_FAVORABLE"
                => "Verificación académica no favorable",
            _ => null
        };

        return especifica ?? (Etiquetas.TryGetValue(tipoDecision, out var etiqueta) ? etiqueta : tipoDecision);
    }

    private static Guid? LeerBecaId(string? datosResumenJson) =>
        Guid.TryParse(LeerTexto(datosResumenJson, "becaId"), out var becaId) && becaId != Guid.Empty
            ? becaId
            : null;

    private static string? LeerTexto(string? datosResumenJson, string propiedad)
    {
        if (string.IsNullOrWhiteSpace(datosResumenJson))
        {
            return null;
        }

        try
        {
            using var documento = JsonDocument.Parse(datosResumenJson);
            return documento.RootElement.ValueKind == JsonValueKind.Object
                && documento.RootElement.TryGetProperty(propiedad, out var valor)
                && valor.ValueKind == JsonValueKind.String
                    ? valor.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
