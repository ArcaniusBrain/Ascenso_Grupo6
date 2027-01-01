using System.Text.Json;

namespace Ascenso.S4.Becas.Infrastructure.Seguridad;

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
/// Protege la frontera privada de S4 (<c>/internal/v1/reservas/{reservaId}/vinculo</c>, ADR-26, SEGURIDAD_INTERSERVICIOS_V1.1).
/// Exige token OAuth2 client_credentials con el scope exacto y rechaza siempre tokens de usuario final.
/// </summary>
public sealed class ValidadorScopeInternoS4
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

        var token = authorizationHeader["Bearer ".Length..].Trim();
        var partes = token.Split('.');
        if (partes.Length != 3)
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "El token Bearer no tiene formato JWT válido.");
        }

        JsonDocument payload;
        try
        {
            payload = JsonDocument.Parse(Base64UrlDecode(partes[1]));
        }
        catch
        {
            return new ResultadoAutorizacionInternaS4(
                EstadoAutorizacionInternaS4.NoAutenticado,
                "No se pudo interpretar el token Bearer.");
        }

        using (payload)
        {
            var root = payload.RootElement;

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

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        var mod = padded.Length % 4;
        if (mod == 2) padded += "==";
        else if (mod == 3) padded += "=";
        return Convert.FromBase64String(padded);
    }
}
