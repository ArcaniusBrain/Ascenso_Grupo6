using System.Text.Json;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Lee el evento de un mensaje de integración (contracts/EVENTOS_E_INTERFACES.md, ADR-13). S4 y S5 publican el
/// evento dentro del sobre <c>IntegrationEventEnvelope</c>, en la propiedad <c>payload</c>; S2 y S3 publican el evento
/// solo. Si el JSON es un objeto con <c>payload</c> de tipo objeto, deserializa ese <c>payload</c>; si no, el JSON completo.
/// </summary>
internal static class LectorEventoIntegracion
{
    private const string PropiedadPayload = "payload";

    public static T Deserializar<T>(string json, JsonSerializerOptions opciones)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        var cuerpo = raiz.ValueKind == JsonValueKind.Object
                     && raiz.TryGetProperty(PropiedadPayload, out var payload)
                     && payload.ValueKind == JsonValueKind.Object
            ? payload
            : raiz;

        return cuerpo.Deserialize<T>(opciones)
               ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
    }
}
