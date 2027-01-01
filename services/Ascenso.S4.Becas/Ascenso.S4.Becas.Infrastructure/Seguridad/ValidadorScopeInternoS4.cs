using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Extensions.Options;

namespace Ascenso.S4.Becas.Infrastructure.Seguridad;

public sealed class SeguridadInternaS4Options
{
    public const string SectionName = "SeguridadInterna";

    /// <summary>Clave simétrica HS256 compartida para tokens M2M internos (si no se usa RS256/Keycloak).</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Clave pública RSA en formato PEM (SPKI) del realm Keycloak para validar tokens M2M RS256.</summary>
    public string PublicKeyPem { get; set; } = string.Empty;

    public string? Issuer { get; set; }
    public string? Audience { get; set; }
    public int ToleranciaRelojSegundos { get; set; } = 60;
}

public enum EstadoAutorizacionInternaS4
{
    Autorizado = 1,
    NoAutenticado = 2,
    Prohibido = 3
}

public sealed record ResultadoAutorizacionInternaS4(
    EstadoAutorizacionInternaS4 Estado,
    string? Motivo = null);

/// <summary>
/// Protege la frontera privada de S4 (<c>/internal/v1/reservas/{reservaId}/vinculo</c> y
/// <c>/internal/v1/beneficios-persona/{personaId}/vigentes</c>, ADR-26, SEGURIDAD_INTERSERVICIOS_V1.1, H-8).
/// Verifica criptográficamente la firma (HS256 o RS256), la vigencia (<c>exp</c>/<c>nbf</c>), el scope exacto requerido
/// y rechaza siempre tokens sin firma, alterados, expirados o de usuario final (fail closed).
/// </summary>
public sealed class ValidadorScopeInternoS4(
    IOptions<SeguridadInternaS4Options> options,
    IRelojNegocio? reloj = null)
{
    public const string ScopeConsultarVinculo = "ofertas.consultar-vinculo";
    public const string ScopeConsultarBeneficios = "beneficios.consultar";

    public ResultadoAutorizacionInternaS4 ValidarAuthorizationHeader(
        string? authorizationHeader,
        string scopeRequerido)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader)
            || !authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "Se requiere credencial Bearer de servicio interno.");
        }

        var cfg = options.Value;
        var tieneHs256 = !string.IsNullOrWhiteSpace(cfg.SigningKey);
        var tieneRs256 = !string.IsNullOrWhiteSpace(cfg.PublicKeyPem);
        if (!tieneHs256 && !tieneRs256)
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "La verificación criptográfica de tokens internos (SeguridadInterna) no está configurada.");
        }

        var token = authorizationHeader["Bearer ".Length..].Trim();
        var partes = token.Split('.');
        if (partes.Length != 3
            || string.IsNullOrWhiteSpace(partes[0])
            || string.IsNullOrWhiteSpace(partes[1])
            || string.IsNullOrWhiteSpace(partes[2]))
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "El token Bearer no tiene formato JWT válido.");
        }

        byte[] headerBytes;
        byte[] payloadBytes;
        byte[] firmaBytes;
        try
        {
            headerBytes = Base64UrlDecode(partes[0]);
            payloadBytes = Base64UrlDecode(partes[1]);
            firmaBytes = Base64UrlDecode(partes[2]);
        }
        catch
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "No se pudo interpretar el token Bearer.");
        }

        string? algoritmo;
        try
        {
            using var headerDoc = JsonDocument.Parse(headerBytes);
            algoritmo = headerDoc.RootElement.TryGetProperty("alg", out var algProp)
                        && algProp.ValueKind == JsonValueKind.String
                ? algProp.GetString()
                : null;
        }
        catch
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "El encabezado del token Bearer es inválido.");
        }

        var contenidoFirmado = Encoding.UTF8.GetBytes($"{partes[0]}.{partes[1]}");
        if (!VerificarFirma(algoritmo, contenidoFirmado, firmaBytes, cfg, tieneHs256, tieneRs256))
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "La firma del token Bearer de servicio interno es inválida.");
        }

        JsonDocument payload;
        try
        {
            payload = JsonDocument.Parse(payloadBytes);
        }
        catch
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "No se pudo interpretar el cuerpo del token Bearer.");
        }

        using (payload)
        {
            var root = payload.RootElement;

            var ahoraUnix = (reloj?.AhoraUtc ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
            var tolerancia = Math.Max(0, cfg.ToleranciaRelojSegundos);

            if (!LeerUnixTime(root, "exp", out var expUnix) || ahoraUnix > expUnix + tolerancia)
            {
                return new ResultadoAutorizacionInternaS4(
                    EstadoAutorizacionInternaS4.NoAutenticado,
                    "El token de servicio interno está expirado o carece de expiración.");
            }

            if (LeerUnixTime(root, "nbf", out var nbfUnix) && ahoraUnix + tolerancia < nbfUnix)
            {
                return new ResultadoAutorizacionInternaS4(
                    EstadoAutorizacionInternaS4.NoAutenticado,
                    "El token de servicio interno aún no es válido.");
            }

            if (!string.IsNullOrWhiteSpace(cfg.Issuer))
            {
                var iss = root.TryGetProperty("iss", out var issProp) && issProp.ValueKind == JsonValueKind.String
                    ? issProp.GetString()
                    : null;
                if (!string.Equals(iss, cfg.Issuer, StringComparison.Ordinal))
                {
                    return new ResultadoAutorizacionInternaS4(
                        EstadoAutorizacionInternaS4.NoAutenticado,
                        "El emisor del token de servicio interno no es válido.");
                }
            }

            if (!string.IsNullOrWhiteSpace(cfg.Audience) && !TieneAudiencia(root, cfg.Audience))
            {
                return new ResultadoAutorizacionInternaS4(
                    EstadoAutorizacionInternaS4.NoAutenticado,
                    "La audiencia del token de servicio interno no es válida.");
            }

            var tieneEmailUsuario = root.TryGetProperty("email", out var emailProp)
                && emailProp.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(emailProp.GetString());

            var tieneRolUsuario = root.TryGetProperty("role", out var roleProp)
                && roleProp.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(roleProp.GetString());

            if (tieneEmailUsuario || tieneRolUsuario)
            {
                return new ResultadoAutorizacionInternaS4(
                    EstadoAutorizacionInternaS4.Prohibido,
                    "Un token de usuario final no está autorizado para operar en la frontera privada de S4.");
            }

            if (!root.TryGetProperty("scope", out var scopeProp) || scopeProp.ValueKind != JsonValueKind.String)
            {
                return new ResultadoAutorizacionInternaS4(
                    EstadoAutorizacionInternaS4.Prohibido,
                    $"El token de servicio no contiene el scope requerido '{scopeRequerido}'.");
            }

            var scopes = (scopeProp.GetString() ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (!scopes.Contains(scopeRequerido, StringComparer.Ordinal))
            {
                return new ResultadoAutorizacionInternaS4(
                    EstadoAutorizacionInternaS4.Prohibido,
                    $"El token de servicio carece del scope requerido '{scopeRequerido}'.");
            }

            return new ResultadoAutorizacionInternaS4(EstadoAutorizacionInternaS4.Autorizado);
        }
    }

    private static bool VerificarFirma(
        string? algoritmo,
        byte[] contenidoFirmado,
        byte[] firmaRecibida,
        SeguridadInternaS4Options cfg,
        bool tieneHs256,
        bool tieneRs256)
    {
        if (string.Equals(algoritmo, "HS256", StringComparison.Ordinal) && tieneHs256)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(cfg.SigningKey));
            var firmaEsperada = hmac.ComputeHash(contenidoFirmado);
            return firmaRecibida.Length == firmaEsperada.Length
                   && CryptographicOperations.FixedTimeEquals(firmaRecibida, firmaEsperada);
        }

        if (string.Equals(algoritmo, "RS256", StringComparison.Ordinal) && tieneRs256)
        {
            try
            {
                using var rsa = RSA.Create();
                rsa.ImportFromPem(cfg.PublicKeyPem);
                return rsa.VerifyData(contenidoFirmado, firmaRecibida, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static bool LeerUnixTime(JsonElement root, string propiedad, out long valor)
    {
        valor = 0;
        return root.TryGetProperty(propiedad, out var prop)
               && prop.ValueKind == JsonValueKind.Number
               && prop.TryGetInt64(out valor);
    }

    private static bool TieneAudiencia(JsonElement root, string audienciaEsperada)
    {
        if (!root.TryGetProperty("aud", out var aud))
        {
            return false;
        }

        if (aud.ValueKind == JsonValueKind.String)
        {
            return string.Equals(aud.GetString(), audienciaEsperada, StringComparison.Ordinal);
        }

        if (aud.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in aud.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String
                    && string.Equals(item.GetString(), audienciaEsperada, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        var mod = padded.Length % 4;
        if (mod == 2) padded += "==";
        else if (mod == 3) padded += "=";
        else if (mod != 0) throw new FormatException("Base64Url inválido.");
        return Convert.FromBase64String(padded);
    }
}
