using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Ascenso.Gateway.Seguridad;

public sealed class SesionTokenGatewayOptions
{
    public const string SectionName = "SesionToken";

    public string Issuer { get; set; } = "ascenso-s1-identidad";
    public string Audience { get; set; } = "ascenso-plataforma";
    public string SigningKey { get; set; } = string.Empty;
    public int ToleranciaRelojSegundos { get; set; } = 60;
}

public sealed record IdentidadActorVerificada(
    Guid UsuarioId,
    string? RolPrincipal,
    string? NombreCompleto,
    string? Cedula,
    Guid? UniversidadId,
    IReadOnlyList<Guid> ProgramasAsignados);

public enum EstadoValidacionJwtGateway
{
    VALIDO = 1,
    INVALIDO = 2,
    NO_CONFIGURADO = 3
}

public sealed record ResultadoValidacionJwtGateway(
    EstadoValidacionJwtGateway Estado,
    IdentidadActorVerificada? Actor = null,
    string? Motivo = null);

/// <summary>
/// Verifica criptográficamente la firma HS256, el emisor, la audiencia y la vigencia de los JWT de sesión
/// emitidos por S1 antes de permitir el paso por YARP y reconstruir cabeceras X-Actor-* confiables (H-8, ADR-09, ADR-11).
/// Falla cerrado (NO_CONFIGURADO) en producción si SesionToken:SigningKey no está configurada.
/// </summary>
public sealed class ValidadorJwtSesionGateway(
    IOptions<SesionTokenGatewayOptions> options,
    IHostEnvironment environment,
    TimeProvider? timeProvider = null)
{
    internal const string ClaveDesarrolloPorDefecto =
        "ascenso-dev-only-signing-key-replace-via-env-var-min-32-bytes";

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public ResultadoValidacionJwtGateway Validar(string token)
    {
        var cfg = options.Value;
        var clave = ResolverClave(cfg);
        if (string.IsNullOrWhiteSpace(clave))
        {
            return new ResultadoValidacionJwtGateway(
                EstadoValidacionJwtGateway.NO_CONFIGURADO,
                Motivo: "La clave de verificación JWT (SesionToken:SigningKey) no está configurada en el Gateway.");
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return Invalido("El token Bearer está vacío.");
        }

        var partes = token.Split('.');
        if (partes.Length != 3
            || string.IsNullOrWhiteSpace(partes[0])
            || string.IsNullOrWhiteSpace(partes[1])
            || string.IsNullOrWhiteSpace(partes[2]))
        {
            return Invalido("El token Bearer no tiene formato JWT válido.");
        }

        byte[] headerBytes;
        byte[] payloadBytes;
        byte[] firmaRecibida;
        try
        {
            headerBytes = Base64UrlDecode(partes[0]);
            payloadBytes = Base64UrlDecode(partes[1]);
            firmaRecibida = Base64UrlDecode(partes[2]);
        }
        catch
        {
            return Invalido("No se pudo decodificar el token Bearer.");
        }

        // 1. Verificar algoritmo explícito HS256 (rechaza alg=none o confusión de algoritmo).
        try
        {
            using var headerDoc = JsonDocument.Parse(headerBytes);
            if (!headerDoc.RootElement.TryGetProperty("alg", out var algProp)
                || algProp.ValueKind != JsonValueKind.String
                || !string.Equals(algProp.GetString(), "HS256", StringComparison.Ordinal))
            {
                return Invalido("Algoritmo de firma JWT no permitido.");
            }
        }
        catch
        {
            return Invalido("El encabezado JWT es inválido.");
        }

        // 2. Verificar firma HMAC-SHA256 en tiempo constante.
        var contenidoFirmado = Encoding.UTF8.GetBytes($"{partes[0]}.{partes[1]}");
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(clave));
        var firmaEsperada = hmac.ComputeHash(contenidoFirmado);

        if (firmaRecibida.Length != firmaEsperada.Length
            || !CryptographicOperations.FixedTimeEquals(firmaRecibida, firmaEsperada))
        {
            return Invalido("La firma del token JWT es inválida.");
        }

        // 3. Verificar claims estándar (iss, aud, exp, nbf, sub) y extraer alcance confiable.
        try
        {
            using var payloadDoc = JsonDocument.Parse(payloadBytes);
            var root = payloadDoc.RootElement;

            if (!string.IsNullOrWhiteSpace(cfg.Issuer))
            {
                var iss = LeerTexto(root, "iss");
                if (!string.Equals(iss, cfg.Issuer, StringComparison.Ordinal))
                {
                    return Invalido("El emisor del token JWT no es válido.");
                }
            }

            if (!string.IsNullOrWhiteSpace(cfg.Audience) && !TieneAudiencia(root, cfg.Audience))
            {
                return Invalido("La audiencia del token JWT no es válida.");
            }

            var ahoraUnix = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
            var tolerancia = Math.Max(0, cfg.ToleranciaRelojSegundos);

            if (!LeerUnixTime(root, "exp", out var expUnix))
            {
                return Invalido("El token JWT carece de fecha de expiración.");
            }

            if (ahoraUnix > expUnix + tolerancia)
            {
                return Invalido("El token JWT ha expirado.");
            }

            if (LeerUnixTime(root, "nbf", out var nbfUnix) && ahoraUnix + tolerancia < nbfUnix)
            {
                return Invalido("El token JWT aún no es válido.");
            }

            var sub = LeerTexto(root, "sub");
            if (!Guid.TryParse(sub, out var usuarioId) || usuarioId == Guid.Empty)
            {
                return Invalido("El token JWT no identifica un usuario válido.");
            }

            var rolPrincipal = ExtraerRolPrincipal(root);
            var nombre = LeerTexto(root, "name");
            var cedula = LeerTexto(root, "cedula");
            Guid? universidadId = Guid.TryParse(LeerTexto(root, "universidad_id"), out var uniId) && uniId != Guid.Empty
                ? uniId
                : null;
            var programas = ExtraerGuids(root, "programas_asignados");

            return new ResultadoValidacionJwtGateway(
                EstadoValidacionJwtGateway.VALIDO,
                new IdentidadActorVerificada(
                    usuarioId,
                    rolPrincipal,
                    nombre,
                    cedula,
                    universidadId,
                    programas));
        }
        catch
        {
            return Invalido("El cuerpo del token JWT es inválido.");
        }
    }

    private string? ResolverClave(SesionTokenGatewayOptions cfg)
    {
        if (!string.IsNullOrWhiteSpace(cfg.SigningKey))
        {
            return cfg.SigningKey;
        }

        return environment.IsDevelopment() ? ClaveDesarrolloPorDefecto : null;
    }

    private static ResultadoValidacionJwtGateway Invalido(string motivo) =>
        new(EstadoValidacionJwtGateway.INVALIDO, Motivo: motivo);

    private static string? LeerTexto(JsonElement root, string propiedad) =>
        root.TryGetProperty(propiedad, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()?.Trim()
            : null;

    private static bool LeerUnixTime(JsonElement root, string propiedad, out long unixSeconds)
    {
        unixSeconds = 0;
        if (!root.TryGetProperty(propiedad, out var prop))
        {
            return false;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out unixSeconds))
        {
            return true;
        }

        return false;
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

    private static string? ExtraerRolPrincipal(JsonElement root)
    {
        if (root.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in roles.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var valor = item.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(valor))
                    {
                        return valor;
                    }
                }
            }
        }

        var rolUnico = LeerTexto(root, "role");
        return string.IsNullOrWhiteSpace(rolUnico) ? null : rolUnico;
    }

    private static IReadOnlyList<Guid> ExtraerGuids(JsonElement root, string propiedad)
    {
        if (!root.TryGetProperty(propiedad, out var prop) || prop.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<Guid>();
        }

        var resultado = new List<Guid>();
        foreach (var item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String
                && Guid.TryParse(item.GetString(), out var id)
                && id != Guid.Empty)
            {
                resultado.Add(id);
            }
        }

        return resultado;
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
