using System.Security.Cryptography;
using System.Text;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Ascenso.S4.Becas.Infrastructure.Seguridad;

/// <summary>
/// Implementación AES-256-GCM nativa de <see cref="ICifradorDatosPago"/> (pendiente técnico D5, ADR-18, DDD-13, H-1).
/// Lee la clave de 32 bytes Base64 desde <c>Seguridad:DatosPagoClaveBase64</c>. En entorno <c>Production</c> falla al
/// arrancar (fail-fast) si falta la clave; en desarrollo/pruebas genera una clave efímera aleatoria en memoria.
/// </summary>
public sealed class CifradorDatosPagoAesGcm : ICifradorDatosPago
{
    public const string ClaveConfiguracion = "Seguridad:DatosPagoClaveBase64";
    private const string Prefijo = "v1:";
    private const int TamanoNonce = 12;
    private const int TamanoTag = 16;

    private readonly byte[] _clave;

    public CifradorDatosPagoAesGcm(IConfiguration configuration, IHostEnvironment? env = null)
    {
        var raw = configuration[ClaveConfiguracion];
        if (!string.IsNullOrWhiteSpace(raw))
        {
            byte[] decodificada;
            try
            {
                decodificada = Convert.FromBase64String(raw.Trim());
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException(
                    $"La configuración '{ClaveConfiguracion}' no es una cadena Base64 válida.",
                    ex);
            }

            if (decodificada.Length != 32)
            {
                throw new InvalidOperationException(
                    $"La clave '{ClaveConfiguracion}' debe tener exactamente 32 bytes (AES-256).");
            }

            _clave = decodificada;
            return;
        }

        if (env is not null && env.IsProduction())
        {
            throw new InvalidOperationException(
                $"La configuración '{ClaveConfiguracion}' es obligatoria en entorno de producción (AES-256-GCM).");
        }

        _clave = RandomNumberGenerator.GetBytes(32);
    }

    public NumeroCuentaCifrado Cifrar(string numeroCuentaPlano)
    {
        var limpio = (numeroCuentaPlano ?? string.Empty).Trim().Replace(" ", string.Empty).Replace("-", string.Empty);
        if (limpio.Length < 4)
        {
            throw new ExcepcionDeDominio(
                "El número de cuenta debe tener al menos 4 caracteres.",
                "DATOS_PAGO_INVALIDOS");
        }

        var textoPlano = Encoding.UTF8.GetBytes(limpio);
        var nonce = RandomNumberGenerator.GetBytes(TamanoNonce);
        var textoCifrado = new byte[textoPlano.Length];
        var tag = new byte[TamanoTag];

        using (var aes = new AesGcm(_clave, TamanoTag))
        {
            aes.Encrypt(nonce, textoPlano, textoCifrado, tag);
        }

        var paquete = new byte[TamanoNonce + TamanoTag + textoCifrado.Length];
        Buffer.BlockCopy(nonce, 0, paquete, 0, TamanoNonce);
        Buffer.BlockCopy(tag, 0, paquete, TamanoNonce, TamanoTag);
        Buffer.BlockCopy(textoCifrado, 0, paquete, TamanoNonce + TamanoTag, textoCifrado.Length);

        var ultimosDigitos = limpio[^4..];
        return new NumeroCuentaCifrado($"{Prefijo}{Convert.ToBase64String(paquete)}", ultimosDigitos);
    }

    public string Descifrar(NumeroCuentaCifrado cifrado)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        if (!cifrado.ValorCifrado.StartsWith(Prefijo, StringComparison.Ordinal))
        {
            throw new ExcepcionDeDominio("Formato de cuenta cifrada no soportado.", "DATOS_PAGO_INVALIDOS");
        }

        var paquete = Convert.FromBase64String(cifrado.ValorCifrado[Prefijo.Length..]);
        if (paquete.Length <= TamanoNonce + TamanoTag)
        {
            throw new ExcepcionDeDominio("Contenido cifrado corrupto.", "DATOS_PAGO_INVALIDOS");
        }

        var nonce = paquete.AsSpan(0, TamanoNonce);
        var tag = paquete.AsSpan(TamanoNonce, TamanoTag);
        var textoCifrado = paquete.AsSpan(TamanoNonce + TamanoTag);
        var textoPlano = new byte[textoCifrado.Length];

        using (var aes = new AesGcm(_clave, TamanoTag))
        {
            aes.Decrypt(nonce, textoCifrado, tag, textoPlano);
        }

        return Encoding.UTF8.GetString(textoPlano);
    }
}
