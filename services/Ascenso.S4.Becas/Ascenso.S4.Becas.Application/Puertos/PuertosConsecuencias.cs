using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Caso "No cumple" proyectado en S4 desde <c>IncumplimientoDetectado.v1</c> de S5 (design.md §4). Es una proyección
/// local (ACL), no un agregado: no decide reglas, solo alimenta <see cref="CasoIncumplimiento"/>.
/// </summary>
public sealed record CasoIncumplimientoProyectado(
    Guid EvaluacionCumplimientoId,
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas,
    DateTimeOffset DetectadoUtc);

/// <summary>
/// Caso pendiente de consecuencia para el coordinador (HU-25.2 paso 1): la evaluación "No cumple" todavía no tiene
/// una <see cref="ConsecuenciaPermanencia"/> en su beca.
/// </summary>
public sealed record CasoPendienteConsecuencia(
    Guid EvaluacionCumplimientoId,
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string? NombreBecario,
    string EstadoBeca,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas,
    DateTimeOffset DetectadoUtc);

/// <summary>
/// Política de consecuencias vigente por programa, proyectada desde <c>PoliticaConsecuenciasConfigurada.v1</c> de S2
/// (HU-25.1, HU-25.2 FA-3 y E8). Sin política proyectada devuelve <c>null</c> y no se ofrece ninguna consecuencia.
/// </summary>
public interface IConsultaPoliticasConsecuencias
{
    Task<IReadOnlyCollection<Consecuencia>?> ObtenerContempladasAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>Casos "No cumple" proyectados desde S5 (design.md §4).</summary>
public interface IConsultaCasosIncumplimiento
{
    Task<CasoIncumplimientoProyectado?> ObtenerAsync(Guid evaluacionCumplimientoId, CancellationToken ct = default);

    /// <summary>
    /// Casos sin consecuencia de las becas de esos programas. "Pendiente" se calcula contra las consecuencias de la
    /// beca (anti join); la proyección nunca se reescribe al aplicar una consecuencia.
    /// </summary>
    Task<IReadOnlyList<CasoPendienteConsecuencia>> ListarPendientesAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default);
}
