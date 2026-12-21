using System.Text.Json;
using Ascenso.Contracts;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests;

/// <summary>
/// Serializa un evento dentro del sobre común <see cref="IntegrationEventEnvelope{TPayload}"/>, igual que el Outbox
/// de S4 y S5 (<c>BecaRepositoryEfCore.CrearMensaje</c>: sobre de <c>object</c> con opciones web, evento en <c>payload</c>).
/// </summary>
internal static class SobreEventoPrueba
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static string Serializar(
        Guid eventId,
        string eventType,
        object payload,
        DateTimeOffset ocurridoEnUtc,
        string productor = "S4")
    {
        var correlacion = Guid.NewGuid();
        var sobre = new IntegrationEventEnvelope<object>(
            eventId,
            eventType,
            1,
            Guid.NewGuid(),
            ocurridoEnUtc,
            productor,
            correlacion,
            correlacion,
            payload);

        return JsonSerializer.Serialize(sobre, Web);
    }
}
