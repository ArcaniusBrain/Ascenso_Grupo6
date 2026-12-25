using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S1.Identidad.Application.Puertos;
using Ascenso.S1.Identidad.Domain.Agregados;
using Ascenso.S1.Identidad.Domain.Servicios;
using Ascenso.S1.Identidad.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ascenso.S1.Identidad.Infrastructure.Mensajeria;

public enum ResultadoConsumoEventoS1
{
    PROCESADO = 1,
    DUPLICADO_OMITIDO = 2,
    EVENTO_NO_RELEVANTE = 3
}

/// <summary>
/// Consumidor idempotente de eventos de integración en S1 (ADR-13, C14):
/// al aceptar una oferta (OfertaAceptada.v1), promueve al titular de POSTULANTE a BECARIO
/// e invalida sus sesiones activas en la misma transacción que la marca Inbox.
/// </summary>
public sealed class ProcesadorEventosIdentidad(
    IdentidadDbContext db,
    IProveedorIdentidadKeycloak keycloak,
    IRelojNegocio reloj,
    ILogger<ProcesadorEventosIdentidad> logger)
{
    public const string NombreConsumidor = "s1.identidad-eventos";
    public const string EventoOfertaAceptada = "OfertaAceptada.v1";

    public static readonly string[] RoutingKeysSoportadas =
    [
        EventoOfertaAceptada
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoConsumoEventoS1> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        var tipo = (eventType ?? string.Empty).Trim();
        if (!string.Equals(tipo, EventoOfertaAceptada, StringComparison.Ordinal))
        {
            return ResultadoConsumoEventoS1.EVENTO_NO_RELEVANTE;
        }

        var yaProcesado = await db.InboxMessages
            .AsNoTracking()
            .AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, ct);

        if (yaProcesado)
        {
            return ResultadoConsumoEventoS1.DUPLICADO_OMITIDO;
        }

        var evento = Deserializar<OfertaAceptadaV1>(payloadJson);
        await PromoverPostulanteABecarioAsync(evento.PostulanteId, ct);

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEventoS1.PROCESADO;
    }

    private async Task PromoverPostulanteABecarioAsync(Guid usuarioId, CancellationToken ct)
    {
        if (usuarioId == Guid.Empty)
        {
            return;
        }

        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null)
        {
            logger.LogWarning(
                "S1 omitió promoción a BECARIO porque el usuario {UsuarioId} no existe en s1_identidad.",
                usuarioId);
            return;
        }

        var tipoBecario = await db.TiposUsuario
            .SingleOrDefaultAsync(t => t.NombreNormalizado == "BECARIO", ct);

        if (tipoBecario is null)
        {
            tipoBecario = TipoUsuario.Crear(
                "BECARIO",
                new[] { CatalogoPermisos.RegistroDecisionesConsultarPropio },
                accesoFinancieroODecision: false,
                esEnlaceUniversidad: false,
                esPredefinido: true);
            await db.TiposUsuario.AddAsync(tipoBecario, ct);
        }

        var idsActuales = usuario.TipoUsuarioIds.ToHashSet();
        var tiposActuales = await db.TiposUsuario
            .Where(t => idsActuales.Contains(t.Id))
            .ToListAsync(ct);

        var idsPostulante = tiposActuales
            .Where(t => string.Equals(t.NombreNormalizado, "POSTULANTE", StringComparison.Ordinal))
            .Select(t => t.Id)
            .ToHashSet();

        var nuevosRoles = idsActuales
            .Where(id => !idsPostulante.Contains(id))
            .Append(tipoBecario.Id)
            .Distinct()
            .ToHashSet();

        if (nuevosRoles.SetEquals(idsActuales))
        {
            return;
        }

        usuario.AsignarRoles(nuevosRoles);

        if (!string.IsNullOrWhiteSpace(usuario.KeycloakUserId))
        {
            try
            {
                await keycloak.CerrarSesionesUsuarioAsync(usuario.KeycloakUserId, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "No se pudieron cerrar sesiones en Keycloak para el usuario {UsuarioId} tras promoverlo a BECARIO; el SelloSeguridad fue rotado en S1.",
                    usuarioId);
            }
        }
    }

    internal static T Deserializar<T>(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        var cuerpo = raiz.ValueKind == JsonValueKind.Object
                     && raiz.TryGetProperty("payload", out var payload)
                     && payload.ValueKind == JsonValueKind.Object
            ? payload
            : raiz;

        return cuerpo.Deserialize<T>(JsonOptions)
               ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
    }
}
