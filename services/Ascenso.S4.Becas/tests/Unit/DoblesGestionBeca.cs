using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S4.Becas.UnitTests;

internal sealed class BecaRepositoryEnMemoria : IBecaRepository
{
    private readonly Dictionary<Guid, Beca> _becas = [];

    public BecaRepositoryEnMemoria(params Beca[] becas)
    {
        foreach (var beca in becas)
        {
            _becas[beca.Id] = beca;
        }
    }

    public Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken ct = default) =>
        Task.FromResult(_becas.GetValueOrDefault(becaId));

    public Task<IReadOnlyList<Guid>> ListarIdsConRevisionAlcanzadaAsync(DateOnly hoyCaracas, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_becas.Values
            .Where(b => b.Estado == EstadoBeca.Suspendida &&
                        b.SuspensionVigente is { Tipo: TipoSuspension.Suspension, AvisoRevisionEnviadoUtc: null, FechaRevision: { } f } &&
                        f <= hoyCaracas)
            .Select(b => b.Id)
            .ToList());
}

internal sealed class UnidadTrabajoEnMemoria : IUnidadTrabajoBecas
{
    public List<RegistroDecision> Decisiones { get; } = [];
    public List<EventoIntegracionSaliente> Eventos { get; } = [];
    public bool SimularConflicto { get; set; }

    public Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default)
    {
        if (SimularConflicto)
        {
            throw new ExcepcionConflictoConcurrencia();
        }

        Decisiones.Add(registro);
        Eventos.AddRange(eventos);
        return Task.CompletedTask;
    }

    public Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        if (SimularConflicto)
        {
            throw new ExcepcionConflictoConcurrencia();
        }

        Eventos.AddRange(eventos);
        return Task.CompletedTask;
    }
}

internal sealed class ReferenciaPersonasEnMemoria(Dictionary<Guid, string> cedulas) : IReferenciaPersonasBeca
{
    public Task<string?> ObtenerCedulaAsync(Guid personaId, CancellationToken ct = default) =>
        Task.FromResult(cedulas.TryGetValue(personaId, out var cedula) ? cedula : null);
}

internal sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
{
    public DateTimeOffset Actual { get; set; } = ahora;
    public DateTimeOffset AhoraUtc => Actual.ToUniversalTime();
    public DateTimeOffset AhoraCaracas => Actual.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
    public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
}
