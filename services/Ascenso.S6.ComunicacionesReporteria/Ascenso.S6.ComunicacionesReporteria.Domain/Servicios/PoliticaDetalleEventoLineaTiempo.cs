using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Arma el detalle de un evento con una lista blanca de campos por tipo y audiencia
/// (HU-28.1; decisión 7 de consultar-linea-tiempo-beca). Nunca devuelve el JSON crudo ni claves fuera de la lista.
/// Para el becario es provisional (Anexo B HU-28.1 #1, aceptado provisionalmente por el usuario el 17-dic-2026):
/// ve los mismos eventos, pero sin justificaciones internas ni rol del actor, salvo el motivo de la suspensión,
/// que el cliente ya confirmó que se le comunica (HU-21.1).
/// </summary>
public static class PoliticaDetalleEventoLineaTiempo
{
    private sealed record ListaBlanca(string[] Interna, string[] Becario);

    private static readonly string[] CamposPago = ["monto", "moneda", "metodo", "fecha", "destinatario"];
    private static readonly string[] CamposPagoBecario = ["monto", "moneda", "fecha"];
    private static readonly string[] CamposIncidencia = ["tipoIncidencia", "fechaIncidenciaUtc"];

    private static readonly IReadOnlyDictionary<string, ListaBlanca> Listas =
        new Dictionary<string, ListaBlanca>(StringComparer.Ordinal)
        {
            [CatalogoEventosLineaTiempo.TipoOfertaAceptada] = new(["periodo", "exigeCompromiso"], ["periodo"]),
            ["COMPROMISO_FIRMADO"] = new(["codigoPeriodo", "firmadoEnUtc"], ["codigoPeriodo", "firmadoEnUtc"]),
            ["PAGO_REGISTRADO"] = new(CamposPago, CamposPagoBecario),
            ["PAGO_CONFIRMADO"] = new(
                [.. CamposPago, "resolucionIncidencia", "descripcionResolucion"],
                [.. CamposPagoBecario, "resolucionIncidencia"]),
            ["PAGO_FALLIDO"] = new(CamposIncidencia, CamposIncidencia),
            ["PAGO_DEVUELTO"] = new(CamposIncidencia, CamposIncidencia),
            ["REPORTE_ACADEMICO"] = new(["codigoPeriodo", "origen", "tardio"], ["codigoPeriodo"]),
            ["CUMPLIMIENTO_EVALUADO"] = new(
                ["codigoPeriodo", "resultado", "condicionesIncumplidas"],
                ["codigoPeriodo", "resultado", "condicionesIncumplidas"]),
            ["SUSPENSION"] = new(
                ["accionRequerida", "fechaRevision", "indefinida"],
                ["accionRequerida", "fechaRevision", "indefinida"]),
            ["REVOCACION"] = new(["incumplimientoGrave", "montoNoDesembolsado", "moneda"], []),
            ["INACTIVACION"] = new(["motivo"], ["motivo"]),
            ["EXCEPCION_RENOVACION"] = new(["codigoPeriodo"], ["codigoPeriodo"])
        };

    /// <summary>Tipos cuya justificación el becario sí ve (el motivo ya se le comunica por HU-21.1).</summary>
    private static readonly HashSet<string> JustificacionVisibleParaBecario = new(StringComparer.Ordinal)
    {
        "SUSPENSION"
    };

    public static DetalleEventoLineaTiempo Construir(EventoLineaTiempo evento, AudienciaLineaTiempo audiencia)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var esBecario = audiencia == AudienciaLineaTiempo.BECARIO;
        var permitidos = Listas.TryGetValue(evento.TipoDecision, out var lista)
            ? (esBecario ? lista.Becario : lista.Interna)
            : [];

        var justificacion = !esBecario || JustificacionVisibleParaBecario.Contains(evento.TipoDecision)
            ? evento.Justificacion
            : null;

        string? actorRol = esBecario ? null : (evento.ActorEsSistema ? "Sistema" : evento.ActorRol);

        return new DetalleEventoLineaTiempo(
            evento.RegistroDecisionId,
            OrdenLineaTiempo.FechaNegocio(evento.OcurridoEnUtc),
            evento.TipoDecision,
            CatalogoEventosLineaTiempo.Etiqueta(evento.TipoDecision, evento.DatosResumenJson),
            evento.Categoria,
            esBecario ? null : evento.EstadoAnterior,
            evento.EstadoNuevo,
            justificacion,
            actorRol,
            ExtraerCampos(evento.DatosResumenJson, permitidos));
    }

    private static IReadOnlyDictionary<string, string?> ExtraerCampos(string? datosJson, IReadOnlyCollection<string> permitidos)
    {
        var campos = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (permitidos.Count == 0 || string.IsNullOrWhiteSpace(datosJson))
        {
            return campos;
        }

        try
        {
            using var documento = JsonDocument.Parse(datosJson);
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
            {
                return campos;
            }

            foreach (var clave in permitidos)
            {
                if (documento.RootElement.TryGetProperty(clave, out var valor))
                {
                    campos[clave] = valor.ValueKind switch
                    {
                        JsonValueKind.Null or JsonValueKind.Undefined => null,
                        JsonValueKind.String => valor.GetString(),
                        _ => valor.GetRawText()
                    };
                }
            }
        }
        catch (JsonException)
        {
            return new Dictionary<string, string?>(StringComparer.Ordinal);
        }

        return campos;
    }
}
