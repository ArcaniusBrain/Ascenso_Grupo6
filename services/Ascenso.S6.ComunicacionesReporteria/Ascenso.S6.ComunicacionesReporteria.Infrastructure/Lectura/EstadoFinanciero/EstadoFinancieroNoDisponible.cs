using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

/// <summary>
/// Puertos del estado financiero cuando MongoDB no está configurado: responden 503 (<c>LECTURA_NO_DISPONIBLE</c>,
/// mismo contrato que RF-28 y RF-34) en lugar de devolver cifras en cero falsas.
/// </summary>
public sealed class EstadoFinancieroNoDisponible
    : IProyeccionEstadoFinanciero,
      IRepositorioExportacionesFinancieras,
      IAlmacenamientoExportacionFinanciera
{
    public const string Codigo = "LECTURA_NO_DISPONIBLE";
    public const string Mensaje = "La información no está disponible en este momento. Intenta más tarde.";

    private static ExcepcionDeDominio Error() => new(Mensaje, Codigo);

    public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default) => throw Error();

    public Task GuardarSnapshotAsync(SnapshotEstadoFinanciero snapshot, CancellationToken ct = default) => throw Error();

    public Task<SnapshotEstadoFinanciero?> ObtenerSnapshotAsync(Guid snapshotId, CancellationToken ct = default) => throw Error();

    public Task GuardarExportacionAsync(ExportacionEstadoFinanciero exportacion, CancellationToken ct = default) => throw Error();

    public Task<ExportacionEstadoFinanciero?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default) => throw Error();

    public Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task GuardarArchivoAsync(ArchivoExportacionFinanciera archivo, CancellationToken ct = default) => throw Error();

    public Task<ArchivoExportacionFinanciera?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default) => throw Error();
}
