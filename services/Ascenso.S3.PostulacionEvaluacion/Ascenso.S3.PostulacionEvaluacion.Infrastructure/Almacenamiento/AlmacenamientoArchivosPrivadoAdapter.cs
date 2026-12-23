using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Almacenamiento;

/// <summary>
/// Adaptador privado desacoplado de IAlmacenamientoArchivos para S3 (ADR-06, compatible con D3).
/// Persiste objetos bajo rutas internas privadas (nunca URLs públicas) y genera enlaces temporales firmados de corta vigencia.
/// </summary>
public sealed class AlmacenamientoArchivosPrivadoAdapter : IAlmacenamientoArchivos
{
    private sealed record ArchivoAlmacenado(
        ReferenciaArchivo Referencia,
        string NombreArchivoOriginal,
        string? TipoMime,
        byte[] Contenido,
        DateTimeOffset GuardadoEnUtc);

    private readonly ConcurrentDictionary<string, ArchivoAlmacenado> _objetos = new(StringComparer.Ordinal);
    private readonly byte[] _claveFirma = RandomNumberGenerator.GetBytes(32);
    private readonly IRelojNegocio _reloj;

    public AlmacenamientoArchivosPrivadoAdapter(IRelojNegocio reloj)
    {
        _reloj = reloj ?? throw new ArgumentNullException(nameof(reloj));
    }

    public Task<ReferenciaArchivo> GuardarAsync(
        SolicitudGuardadoArchivo solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ct.ThrowIfCancellationRequested();

        if (solicitud.Contenido is null || solicitud.Contenido.Length == 0)
        {
            throw new ExcepcionDeDominio(
                "El archivo del documento no puede estar vacío.",
                "DOCUMENTO_ARCHIVO_VACIO");
        }

        var rutaInterna =
            $"postulaciones/{solicitud.PostulacionId:D}/documentos/{solicitud.DocumentoId:D}/{Guid.NewGuid():N}";
        var referencia = new ReferenciaArchivo(rutaInterna);

        var copiaContenido = new byte[solicitud.Contenido.Length];
        Buffer.BlockCopy(solicitud.Contenido, 0, copiaContenido, 0, solicitud.Contenido.Length);

        _objetos[referencia.RutaFirebase] = new ArchivoAlmacenado(
            referencia,
            solicitud.NombreArchivoOriginal,
            solicitud.TipoMime,
            copiaContenido,
            _reloj.AhoraUtc);

        return Task.FromResult(referencia);
    }

    public Task<EnlaceDescargaTemporal> GenerarEnlaceTemporalAsync(
        ReferenciaArchivo referencia,
        TimeSpan vigencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(referencia);
        ct.ThrowIfCancellationRequested();

        if (!_objetos.ContainsKey(referencia.RutaFirebase))
        {
            throw new ExcepcionDeDominio(
                "El archivo solicitado no existe en el almacenamiento privado.",
                "ARCHIVO_NO_ENCONTRADO");
        }

        var duracion = vigencia > TimeSpan.Zero ? vigencia : TimeSpan.FromMinutes(5);
        var expiraEnUtc = _reloj.AhoraUtc.Add(duracion);
        var expUnix = expiraEnUtc.ToUnixTimeSeconds();
        var firma = CalcularFirma(referencia.RutaFirebase, expUnix);

        var urlTemporal =
            $"https://storage.privado.ascenso.local/v1/objetos/{Uri.EscapeDataString(referencia.RutaFirebase)}?exp={expUnix}&sig={firma}";

        return Task.FromResult(new EnlaceDescargaTemporal(urlTemporal, expiraEnUtc));
    }

    public bool Contiene(ReferenciaArchivo referencia)
        => referencia is not null && _objetos.ContainsKey(referencia.RutaFirebase);

    private string CalcularFirma(string rutaInterna, long expUnix)
    {
        var carga = Encoding.UTF8.GetBytes($"{rutaInterna}|{expUnix}");
        var hash = HMACSHA256.HashData(_claveFirma, carga);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
