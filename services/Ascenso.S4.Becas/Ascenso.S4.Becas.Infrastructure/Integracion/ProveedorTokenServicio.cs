using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.S4.Becas.Infrastructure.Integracion;

/// <summary>Token OAuth2 del cliente de servicio de S4 para sus llamadas privadas (SEGURIDAD_INTERSERVICIOS).</summary>
public interface IProveedorTokenServicio
{
    Task<string?> ObtenerTokenAsync(CancellationToken ct = default);

    Task<string?> ObtenerTokenAsync(string scope, string? claveTokenEstatico = null, CancellationToken ct = default) =>
        ObtenerTokenAsync(ct);
}

/// <summary>
/// Obtiene el token <c>client_credentials</c> del cliente <c>ascenso-s4-becas</c> en Keycloak por scope
/// (<c>otp.consumir</c>, <c>fondos.reservar</c>, <c>fondos.liberar</c>) y lo guarda en caché hasta 30 s antes
/// de su vencimiento. Para desarrollo sin Keycloak acepta tokens estáticos por configuración local.
/// </summary>
public sealed class ProveedorTokenServicioKeycloak(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    TimeProvider reloj,
    ILogger<ProveedorTokenServicioKeycloak> logger) : IProveedorTokenServicio
{
    public const string NombreCliente = "s4-token-servicio";
    public const string ClaveTokenEstatico = "ServiciosInternos:S1TokenServicio";
    public const string ClaveTokenEstaticoS2 = "ServiciosInternos:S2TokenServicio";
    public const string ClaveTokenEndpoint = "ServiciosInternos:Keycloak:TokenEndpoint";
    public const string ClaveClientId = "ServiciosInternos:Keycloak:ClientId";
    public const string ClaveClientSecret = "ServiciosInternos:Keycloak:ClientSecret";
    public const string ClaveScope = "ServiciosInternos:Keycloak:Scope";
    public const string ScopePorDefecto = "otp.consumir";

    private static readonly TimeSpan MargenRenovacion = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _candado = new(1, 1);
    private readonly ConcurrentDictionary<string, (string Token, DateTimeOffset VenceEnUtc)> _cachePorScope = new(StringComparer.Ordinal);

    public Task<string?> ObtenerTokenAsync(CancellationToken ct = default) =>
        ObtenerTokenAsync(configuration[ClaveScope] ?? ScopePorDefecto, ClaveTokenEstatico, ct);

    public async Task<string?> ObtenerTokenAsync(
        string scope,
        string? claveTokenEstatico = null,
        CancellationToken ct = default)
    {
        var claveEstatica = string.IsNullOrWhiteSpace(claveTokenEstatico) ? ClaveTokenEstatico : claveTokenEstatico;
        var estatico = configuration[claveEstatica];
        if (!string.IsNullOrWhiteSpace(estatico))
        {
            return estatico;
        }

        var scopeEfectivo = string.IsNullOrWhiteSpace(scope)
            ? (configuration[ClaveScope] ?? ScopePorDefecto)
            : scope.Trim();

        var endpoint = configuration[ClaveTokenEndpoint];
        var clientId = configuration[ClaveClientId];
        var secreto = configuration[ClaveClientSecret];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(secreto))
        {
            return null;
        }

        if (_cachePorScope.TryGetValue(scopeEfectivo, out var entrada)
            && reloj.GetUtcNow() < entrada.VenceEnUtc - MargenRenovacion)
        {
            return entrada.Token;
        }

        await _candado.WaitAsync(ct);
        try
        {
            if (_cachePorScope.TryGetValue(scopeEfectivo, out entrada)
                && reloj.GetUtcNow() < entrada.VenceEnUtc - MargenRenovacion)
            {
                return entrada.Token;
            }

            var cliente = httpClientFactory.CreateClient(NombreCliente);
            using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = secreto,
                ["scope"] = scopeEfectivo
            });

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            using var respuesta = await cliente.PostAsync(endpoint, formulario, cts.Token);
            if (!respuesta.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Keycloak respondió {Estado} al pedir el token de servicio de S4 para scope {Scope}.",
                    (int)respuesta.StatusCode,
                    scopeEfectivo);
                return null;
            }

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaToken>(cancellationToken: cts.Token);
            if (string.IsNullOrWhiteSpace(cuerpo?.AccessToken))
            {
                return null;
            }

            var vence = reloj.GetUtcNow().AddSeconds(Math.Max(cuerpo.ExpiresIn, 0));
            _cachePorScope[scopeEfectivo] = (cuerpo.AccessToken, vence);
            return cuerpo.AccessToken;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo obtener el token de servicio de S4 ({Scope}): {Tipo}.", scopeEfectivo, ex.GetType().Name);
            return null;
        }
        finally
        {
            _candado.Release();
        }
    }

    private sealed record RespuestaToken(
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
