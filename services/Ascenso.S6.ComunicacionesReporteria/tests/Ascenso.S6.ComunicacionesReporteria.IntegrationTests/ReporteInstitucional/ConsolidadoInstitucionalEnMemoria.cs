using System.Collections.Concurrent;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.ReporteInstitucional;

/// <summary>
/// Doble de prueba en memoria del consolidado institucional para las pruebas de la API. En producción, sin
/// <c>LecturaMongo</c>, S6 usa <c>ConsolidadoInstitucionalNoDisponible</c> y responde 503.
/// </summary>
public sealed class ConsolidadoInstitucionalEnMemoria : IProyeccionConsolidadoInstitucional, IRepositorioSolicitudesInstitucionales
{
    private readonly ConcurrentDictionary<Guid, SolicitudReporteInstitucional> _solicitudes = new();
    private readonly ConcurrentDictionary<string, byte> _periodos = new(StringComparer.OrdinalIgnoreCase);
    private volatile DatosConsolidado _datos = DatosConsolidado.Vacios;

    /// <summary>Reemplaza los hechos y los periodos registrados (siembra de pruebas o desarrollo).</summary>
    public void Sembrar(DatosConsolidado datos, IEnumerable<string> periodosRegistrados)
    {
        _datos = datos;
        _periodos.Clear();
        foreach (var periodo in periodosRegistrados)
        {
            var clave = ClavePeriodo(periodo);
            if (clave is not null)
            {
                _periodos[clave] = 0;
            }
        }
    }

    public Task<bool> ExistePeriodoAsync(string codigoPeriodo, CancellationToken ct = default)
    {
        var clave = ClavePeriodo(codigoPeriodo);
        return Task.FromResult(clave is not null && _periodos.ContainsKey(clave));
    }

    public Task<DatosConsolidado> CargarHechosAsync(CriterioDesglose criterio, CancellationToken ct = default) =>
        Task.FromResult(_datos);

    public Task<SolicitudReporteInstitucional?> ObtenerAsync(Guid solicitudId, CancellationToken ct = default) =>
        Task.FromResult(_solicitudes.TryGetValue(solicitudId, out var solicitud) ? solicitud : null);

    public Task GuardarAsync(SolicitudReporteInstitucional solicitud, CancellationToken ct = default)
    {
        _solicitudes[solicitud.Id] = solicitud;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> ListarPreparandoAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_solicitudes.Values
            .Where(s => s.Estado == EstadoSolicitudInstitucional.PREPARANDO)
            .Select(s => s.Id)
            .ToList());

    private static string? ClavePeriodo(string? codigo) =>
        CodigoPeriodoComparable.TryCrear(codigo, out var periodo) ? periodo!.Valor : null;
}
