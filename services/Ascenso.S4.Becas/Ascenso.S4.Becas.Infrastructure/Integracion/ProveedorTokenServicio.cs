using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.S4.Becas.Infrastructure.Integracion;

/// <summary>Token OAuth2 del cliente de servicio de S4 para sus llamadas privadas (SEGURIDAD_INTERSERVICIOS).</summary>
public interface IProveedorTokenServicio
{
    Task<string?> ObtenerTokenAsync(CancellationToken ct = default);
}

/// <summary>
/// Obtiene el token <c>client_credentials</c> del cliente <c>ascenso-s4-becas</c> en Keycloak (scope <c>otp.consumir</c>)
/// y lo guarda en caché hasta 30 s antes de su vencimiento. Para desarrollo sin Keycloak acepta un token estático
/// (<c>ServiciosInternos:S1TokenServicio</c>), igual que el patrón S2 → S4. Los secretos solo viven en configuración local.
/// </summary>
public sealed class ProveedorTokenServicioKeycloak(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    TimeProvider reloj,
    ILogger<ProveedorTokenServicioKeycloak> logger) : IProveedorTokenServicio
{
    public const string NombreCliente = "s4-token-servicio";
    public const string ClaveTokenEstatico = "ServiciosInternos:S1TokenServicio";
    public const string ClaveTokenEndpoint = "ServiciosInternos:Keycloak:TokenEndpoint";
    public const string ClaveClientId = "ServiciosInternos:Keycloak:ClientId";
    public const string ClaveClientSecret = "ServiciosInternos:Keycloak:ClientSecret";
    public const string ClaveScope = "ServiciosInternos:Keycloak:Scope";
    public const string ScopePorDefecto = "otp.consumir";

    private static readonly TimeSpan MargenRenovacion = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _candado = new(1, 1);
    private string? _token;
    private DateTimeOffset _venceEnUtc;

    public async Task<string?> ObtenerTokenAsync(CancellationToken ct = default)
    {
        var estatico = configuration[ClaveTokenEstatico];
        if (!string.IsNullOrWhiteSpace(estatico))
        {
            return estatico;
        }

        var endpoint = configuration[ClaveTokenEndpoint];
        var clientId = configuration[ClaveClientId];
        var secreto = configuration[ClaveClientSecret];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(secreto))
        {
            return null;
        }

        if (_token is not null && reloj.GetUtcNow() < _venceEnUtc - MargenRenovacion)
        {
            return _token;
        }

        await _candado.WaitAsync(ct);
        try
        {
            if (_token is not null && reloj.GetUtcNow() < _venceEnUtc - MargenRenovacion)
            {
                return _token;
            }

            var cliente = httpClientFactory.CreateClient(NombreCliente);
            using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = secreto,
                ["scope"] = configuration[ClaveScope] ?? ScopePorDefecto
            });

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            using var respuesta = await cliente.PostAsync(endpoint, formulario, cts.Token);
            if (!respuesta.IsSuccessStatusCode)
            {
                logger.LogWarning("Keycloak respondió {Estado} al pedir el token de servicio de S4.", (int)respuesta.StatusCode);
                return null;
            }

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaToken>(cancellationToken: cts.Token);
            if (string.IsNullOrWhiteSpace(cuerpo?.AccessToken))
            {
                return null;
            }

            _token = cuerpo.AccessToken;
            _venceEnUtc = reloj.GetUtcNow().AddSeconds(Math.Max(cuerpo.ExpiresIn, 0));
            return _token;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo obtener el token de servicio de S4: {Tipo}.", ex.GetType().Name);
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
