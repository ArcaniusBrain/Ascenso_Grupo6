using System.Collections.Concurrent;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Academico;

/// <summary>
/// Adaptador configurable de IFuenteAcademicaS3 que garantiza precedencia estricta API_UNIVERSIDAD > REGISTRO_MANUAL (C5, R35)
/// sin realizar llamadas síncronas a S5 (ADR-02).
/// </summary>
public sealed class FuenteAcademicaS3Configurable : IFuenteAcademicaS3
{
    private readonly record struct ClavePromedio(Guid PostulanteId, Guid UniversidadId, string CodigoPeriodo);

    private sealed class RegistroPorVia
    {
        public PromedioCertificado? Api { get; set; }
        public PromedioCertificado? Manual { get; set; }
    }

    private readonly ConcurrentDictionary<ClavePromedio, RegistroPorVia> _registros = new();

    public void RegistrarPromedioApi(
        Guid postulanteId,
        Guid universidadId,
        string codigoPeriodo,
        decimal valor,
        string origen,
        DateTimeOffset? fechaRegistroUtc = null)
    {
        var promedio = new PromedioCertificado(
            new Promedio(valor),
            ViaDatosAcademicos.API_UNIVERSIDAD,
            origen,
            fechaRegistroUtc ?? DateTimeOffset.UtcNow);

        Registrar(postulanteId, universidadId, codigoPeriodo, promedio);
    }

    public void RegistrarPromedioManual(
        Guid postulanteId,
        Guid universidadId,
        string codigoPeriodo,
        decimal valor,
        string origen,
        DateTimeOffset? fechaRegistroUtc = null)
    {
        var promedio = new PromedioCertificado(
            new Promedio(valor),
            ViaDatosAcademicos.REGISTRO_MANUAL,
            origen,
            fechaRegistroUtc ?? DateTimeOffset.UtcNow);

        Registrar(postulanteId, universidadId, codigoPeriodo, promedio);
    }

    public void Registrar(
        Guid postulanteId,
        Guid universidadId,
        string codigoPeriodo,
        PromedioCertificado promedio)
    {
        ArgumentNullException.ThrowIfNull(promedio);
        var clave = CrearClave(postulanteId, universidadId, codigoPeriodo);

        var entrada = _registros.GetOrAdd(clave, _ => new RegistroPorVia());
        lock (entrada)
        {
            if (promedio.ViaEntrada == ViaDatosAcademicos.API_UNIVERSIDAD)
            {
                entrada.Api = promedio;
            }
            else if (promedio.ViaEntrada == ViaDatosAcademicos.REGISTRO_MANUAL)
            {
                entrada.Manual = promedio;
            }
        }
    }

    public void Limpiar() => _registros.Clear();

    public Task<PromedioCertificado?> ObtenerPromedioAsync(
        Guid postulanteId,
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var clave = CrearClave(postulanteId, universidadId, codigoPeriodo);
        if (!_registros.TryGetValue(clave, out var entrada))
        {
            return Task.FromResult<PromedioCertificado?>(null);
        }

        lock (entrada)
        {
            // R35: el promedio entregado por la API universitaria prevalece siempre sobre el registro manual.
            var elegido = entrada.Api ?? entrada.Manual;
            return Task.FromResult(elegido);
        }
    }

    private static ClavePromedio CrearClave(Guid postulanteId, Guid universidadId, string codigoPeriodo)
        => new(postulanteId, universidadId, (codigoPeriodo ?? string.Empty).Trim().ToUpperInvariant());
}
