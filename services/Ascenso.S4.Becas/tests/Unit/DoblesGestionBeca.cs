using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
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

    public Task<Beca?> ObtenerPorDesembolsoIdAsync(Guid desembolsoId, CancellationToken ct = default) =>
        Task.FromResult(_becas.Values.FirstOrDefault(b => b.Desembolsos.Any(d => d.Id == desembolsoId)));

    public Task<Beca?> ObtenerPorReservaRenovacionAsync(Guid reservaId, CancellationToken ct = default) =>
        Task.FromResult(_becas.Values.FirstOrDefault(b => b.SolicitudesRenovacion.Any(s => s.ReservaId == reservaId)));

    public Task<IReadOnlyList<Guid>> ListarIdsConRevisionAlcanzadaAsync(DateOnly hoyCaracas, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_becas.Values
            .Where(b => b.Estado == EstadoBeca.Suspendida &&
                        b.SuspensionVigente is { Tipo: TipoSuspension.Suspension, AvisoRevisionEnviadoUtc: null, FechaRevision: { } f } &&
                        f <= hoyCaracas)
            .Select(b => b.Id)
            .ToList());

    /// <summary>Decisiones confirmadas que consulta la idempotencia de la revocación (se enlaza a la unidad de trabajo).</summary>
    public UnidadTrabajoEnMemoria? Unidad { get; set; }

    public Task<bool> ExisteRevocacionConOperacionAsync(Guid becaId, Guid operationId, CancellationToken ct = default) =>
        ExisteDecisionConOperacionAsync(TipoDecision.REVOCACION, TipoSujeto.BECA, becaId, operationId, ct);

    public Task<bool> ExisteDecisionConOperacionAsync(
        TipoDecision tipo,
        TipoSujeto tipoSujeto,
        Guid sujetoId,
        Guid operationId,
        CancellationToken ct = default) =>
        Task.FromResult(Unidad?.Decisiones.Any(d =>
            d.Tipo == tipo &&
            d.Sujeto.Tipo == tipoSujeto &&
            d.Sujeto.Id == sujetoId.ToString("D") &&
            d.CorrelationId == operationId) ?? false);
}

internal sealed class ValidadorOtpFalso : IValidadorOtp
{
    public enum Resultado { Consumido, Invalido, Bloqueado, NoDisponible }

    public Resultado Respuesta { get; set; } = Resultado.Consumido;
    public List<(Guid UsuarioId, Ascenso.SharedKernel.Seguridad.TipoOperacionSensible Operacion, Guid RecursoId, Guid ChallengeId, string Codigo, Guid OperationId)> Llamadas { get; } = [];

    public Task ValidarYConsumirAsync(
        Guid usuarioId,
        Ascenso.SharedKernel.Seguridad.TipoOperacionSensible operacion,
        Guid recursoId,
        Guid challengeId,
        string codigo,
        Guid operationId,
        CancellationToken ct = default)
    {
        Llamadas.Add((usuarioId, operacion, recursoId, challengeId, codigo, operationId));
        return Respuesta switch
        {
            Resultado.Invalido => throw ErroresOtp.Invalido(),
            Resultado.Bloqueado => throw ErroresOtp.Bloqueado(),
            Resultado.NoDisponible => throw ErroresOtp.NoDisponible(),
            _ => Task.CompletedTask
        };
    }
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

    public int ConfirmacionesSinDecision { get; private set; }

    public Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        if (SimularConflicto)
        {
            throw new ExcepcionConflictoConcurrencia();
        }

        ConfirmacionesSinDecision++;
        Eventos.AddRange(eventos);
        return Task.CompletedTask;
    }
}

internal sealed class BeneficiosPersonaRepositoryEnMemoria(params BeneficiosPersona[] personas)
    : IBeneficiosPersonaRepository
{
    private readonly List<BeneficiosPersona> _personas = [.. personas];

    public Task<BeneficiosPersona?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default) =>
        Task.FromResult(_personas.FirstOrDefault(p => p.PostulanteId == postulanteId));

    public void Agregar(BeneficiosPersona beneficios) => _personas.Add(beneficios);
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
