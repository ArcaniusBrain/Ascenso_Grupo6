using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;

/// <summary>
/// Repositorio del agregado <see cref="Consulta"/> en S6 (PostgreSQL schema s6_comunicaciones).
/// </summary>
public interface IRepositorioConsultas
{
    Task<Consulta?> ObtenerPorIdAsync(Guid consultaId, CancellationToken ct = default);

    Task<(IReadOnlyList<Consulta> Items, int Total)> ListarPorAutorAsync(
        Guid autorUsuarioId,
        EstadoConsulta? estado,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);

    Task<(IReadOnlyList<Consulta> Items, int Total)> ListarPorProgramasAsync(
        IReadOnlyCollection<Guid> programasAsignados,
        EstadoConsulta? estado,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);

    Task AgregarAsync(Consulta consulta, CancellationToken ct = default);
}
