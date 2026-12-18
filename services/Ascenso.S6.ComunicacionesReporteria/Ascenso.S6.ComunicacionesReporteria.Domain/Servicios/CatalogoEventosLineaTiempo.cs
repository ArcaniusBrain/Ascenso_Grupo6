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
            ["RENOVACION_RECHAZADA"] = CategoriaEventoLineaTiempo.RENOVACION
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
            ["RENOVACION_RECHAZADA"] = "Renovación rechazada"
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

    /// <summary>Nombre legible del tipo; un tipo desconocido se muestra con su texto original.</summary>
    public static string Etiqueta(string tipoDecision) =>
        Etiquetas.TryGetValue(tipoDecision, out var etiqueta) ? etiqueta : tipoDecision;

    private static Guid? LeerBecaId(string? datosResumenJson)
    {
        if (string.IsNullOrWhiteSpace(datosResumenJson))
        {
            return null;
        }

        try
        {
            using var documento = JsonDocument.Parse(datosResumenJson);
            if (documento.RootElement.ValueKind == JsonValueKind.Object
                && documento.RootElement.TryGetProperty("becaId", out var valor)
                && valor.ValueKind == JsonValueKind.String
                && Guid.TryParse(valor.GetString(), out var becaId)
                && becaId != Guid.Empty)
            {
                return becaId;
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
