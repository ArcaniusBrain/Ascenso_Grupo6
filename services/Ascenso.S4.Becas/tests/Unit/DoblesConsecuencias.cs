using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Política de consecuencias vigente por programa en memoria (HU-25.1, HU-25.2 E8).</summary>
internal sealed class PoliticasConsecuenciasEnMemoria : IConsultaPoliticasConsecuencias
{
    private readonly Dictionary<Guid, IReadOnlyCollection<Consecuencia>> _politicas = [];

    public void Guardar(Guid programaId, params Consecuencia[] contempladas) => _politicas[programaId] = contempladas;

    public Task<IReadOnlyCollection<Consecuencia>?> ObtenerContempladasAsync(Guid programaId, CancellationToken ct = default) =>
        Task.FromResult(_politicas.TryGetValue(programaId, out var contempladas) ? contempladas : null);
}

/// <summary>Casos "No cumple" proyectados en memoria; "pendiente" se calcula contra las becas (anti join).</summary>
internal sealed class CasosIncumplimientoEnMemoria(params Beca[] becas) : IConsultaCasosIncumplimiento
{
    private readonly List<CasoIncumplimientoProyectado> _casos = [];

    public CasoIncumplimientoProyectado Agregar(Beca beca, string condicion = "Promedio mínimo 14", string periodo = "2026-2")
    {
        var caso = new CasoIncumplimientoProyectado(
            Guid.NewGuid(), Guid.NewGuid(), beca.Id, periodo, [condicion], FabricaBecasPrueba.Ahora);
        _casos.Add(caso);
        return caso;
    }

    public Task<CasoIncumplimientoProyectado?> ObtenerAsync(Guid evaluacionCumplimientoId, CancellationToken ct = default) =>
        Task.FromResult(_casos.FirstOrDefault(c => c.EvaluacionCumplimientoId == evaluacionCumplimientoId));

    public Task<IReadOnlyList<CasoPendienteConsecuencia>> ListarPendientesAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CasoPendienteConsecuencia>>((
            from c in _casos
            join b in becas on c.BecaId equals b.Id
            where programaIds.Contains(b.ProgramaId) && !b.TieneConsecuenciaPara(c.EvaluacionCumplimientoId)
            select new CasoPendienteConsecuencia(
                c.EvaluacionCumplimientoId,
                b.Id,
                b.ProgramaId,
                b.PostulanteId,
                null,
                b.Estado.ToString(),
                c.CodigoPeriodo,
                c.CondicionesIncumplidas,
                c.DetectadoUtc)).ToList());
}
