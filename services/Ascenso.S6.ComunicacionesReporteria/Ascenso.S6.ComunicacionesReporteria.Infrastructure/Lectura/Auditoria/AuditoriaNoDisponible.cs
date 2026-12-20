using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;

/// <summary>
/// Puertos de auditoría cuando MongoDB no está configurado: responden 503 (<c>LECTURA_NO_DISPONIBLE</c>,
/// mismo contrato que RF-28, RF-34 y RF-23).
/// </summary>
public sealed class AuditoriaNoDisponible
    : IConsultaAuditoriaDecisiones,
      IProyeccionAuditoriaFondos,
      IRepositorioExportacionesAuditoria,
      IAlmacenamientoExportacionAuditoria
{
    public const string Codigo = "LECTURA_NO_DISPONIBLE";
    public const string Mensaje = "La información no está disponible en este momento. Intenta más tarde.";

    private static ExcepcionDeDominio Error() => new(Mensaje, Codigo);

    public Task<IReadOnlyList<DecisionAuditoriaEntrada>> ConsultarDecisionesAsync(Guid? programaId, CancellationToken ct = default) => throw Error();

    public Task<bool> ExistenDecisionesAsync(Guid? programaId, CancellationToken ct = default) => throw Error();

    public Task<IReadOnlyDictionary<Guid, string>> ObtenerMetodosPorPagoAsync(IReadOnlyCollection<Guid> pagoIds, CancellationToken ct = default) => throw Error();

    public Task<bool> ExisteProgramaAsync(Guid programaId, CancellationToken ct = default) => throw Error();

    public Task<IReadOnlyList<Guid>> ListarProgramasConocidosAsync(CancellationToken ct = default) => throw Error();

    public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default) => throw Error();

    public Task GuardarExportacionAsync(ExportacionAuditoria exportacion, CancellationToken ct = default) => throw Error();

    public Task<ExportacionAuditoria?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default) => throw Error();

    public Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task GuardarArchivoAsync(ArchivoExportacionAuditoria archivo, CancellationToken ct = default) => throw Error();

    public Task<ArchivoExportacionAuditoria?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default) => throw Error();
}
