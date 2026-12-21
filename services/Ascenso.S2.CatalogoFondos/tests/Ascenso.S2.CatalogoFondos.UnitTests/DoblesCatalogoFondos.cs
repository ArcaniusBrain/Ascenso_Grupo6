using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Calendario;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.UnitTests;

internal sealed class RelojPruebaS2(DateTimeOffset inicialUtc) : IRelojNegocio
{
    public DateTimeOffset AhoraUtc { get; set; } = inicialUtc;
    public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(TimeSpan.FromHours(-4));
    public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
}

internal sealed class CalendarioRepoEnMemoria : ICalendarioAcademicoRepository
{
    public CalendarioAcademico? Institucional { get; set; }

    public Task<CalendarioAcademico?> ObtenerInstitucionalAsync(CancellationToken ct = default) =>
        Task.FromResult(Institucional);

    public Task AgregarAsync(CalendarioAcademico calendario, CancellationToken ct = default)
    {
        Institucional = calendario;
        return Task.CompletedTask;
    }
}

internal sealed class ProgramaRepoEnMemoria : IProgramaRepository
{
    public List<Programa> Items { get; } = [];

    public Task<Programa?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Id == id));

    public Task<bool> ExisteNombreNormalizadoAsync(string nombreNormalizado, Guid? excluirProgramaId = null, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(p => p.NombreNormalizado == nombreNormalizado && (!excluirProgramaId.HasValue || p.Id != excluirProgramaId.Value)));

    public Task<IReadOnlyList<Programa>> ListarTodosAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Programa>>(Items.ToList());

    public Task<int> ContarPorPeriodoAsync(CodigoPeriodo codigoPeriodo, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(p => p.PeriodoInicio == codigoPeriodo));

    public Task AgregarAsync(Programa programa, CancellationToken ct = default)
    {
        Items.Add(programa);
        return Task.CompletedTask;
    }
}

internal sealed class UniversidadRepoEnMemoria : IUniversidadAliadaRepository
{
    public List<UniversidadAliada> Items { get; } = [];

    public Task<UniversidadAliada?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Id == id));

    public Task<bool> ExisteNombreNormalizadoAsync(string nombreNormalizado, Guid? excluirUniversidadId = null, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(u => u.NombreNormalizado == nombreNormalizado && (!excluirUniversidadId.HasValue || u.Id != excluirUniversidadId.Value)));

    public Task<IReadOnlyList<UniversidadAliada>> ListarTodasAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<UniversidadAliada>>(Items.ToList());

    public Task AgregarAsync(UniversidadAliada universidad, CancellationToken ct = default)
    {
        Items.Add(universidad);
        return Task.CompletedTask;
    }
}

internal sealed class DonanteRepoEnMemoria : IDonanteRepository
{
    public List<Donante> Items { get; } = [];

    public Task<Donante?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(d => d.Id == id));

    public Task<bool> ExisteNombreNormalizadoAsync(string nombreNormalizado, Guid? excluirDonanteId = null, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(d => d.NombreNormalizado == nombreNormalizado && (!excluirDonanteId.HasValue || d.Id != excluirDonanteId.Value)));

    public Task<IReadOnlyList<Donante>> ListarTodosAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Donante>>(Items.ToList());

    public Task AgregarAsync(Donante donante, CancellationToken ct = default)
    {
        Items.Add(donante);
        return Task.CompletedTask;
    }
}

internal sealed class PresupuestoRepoEnMemoria : IPresupuestoProgramaRepository
{
    public List<PresupuestoPrograma> Items { get; } = [];

    public Task<PresupuestoPrograma?> ObtenerPorProgramaIdAsync(Guid programaId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(p => p.ProgramaId == programaId));

    public Task<PresupuestoPrograma?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Reservas.Any(r => r.Id == reservaId)));

    public Task<PresupuestoPrograma?> ObtenerPorOperationIdAsync(Guid operationId, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Reservas.Any(r => r.OperationId == operationId)));

    public Task<IReadOnlyList<ReservaPresupuesto>> ListarReservasSinVinculoAnterioresAAsync(DateTimeOffset limiteUtc, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReservaPresupuesto>>(
            Items.SelectMany(p => p.Reservas)
                .Where(r => r.Estado == EstadoReservaPresupuesto.RESERVADA && r.CreadaEnUtc <= limiteUtc)
                .ToList());

    public Task AgregarAsync(PresupuestoPrograma presupuesto, CancellationToken ct = default)
    {
        Items.Add(presupuesto);
        return Task.CompletedTask;
    }
}

internal sealed class ConsultorDonantesEnMemoria(DonanteRepoEnMemoria donantes) : IConsultorDonantesYAportes
{
    public Task<bool> ExistenDonantesRegistradosAsync(CancellationToken ct = default) =>
        Task.FromResult(donantes.Items.Count > 0);

    public Task<DonanteRegistradoInfo?> ObtenerDonanteAsync(Guid donanteId, CancellationToken ct = default)
    {
        var d = donantes.Items.FirstOrDefault(x => x.Id == donanteId);
        return Task.FromResult(d is null ? null : new DonanteRegistradoInfo(d.Id, d.Nombre));
    }

    public Task<IReadOnlyDictionary<Guid, AportesDonanteEnPrograma>> ObtenerAportesPorProgramaAsync(Guid programaId, CancellationToken ct = default)
    {
        var dict = new Dictionary<Guid, AportesDonanteEnPrograma>();
        foreach (var d in donantes.Items)
        {
            var aportes = d.Aportes.Where(a => a.ProgramaId == programaId).ToList();
            if (aportes.Count > 0)
            {
                dict[d.Id] = new AportesDonanteEnPrograma(d.Id, d.Nombre, aportes.Sum(a => a.Monto.Cantidad), aportes[0].Monto.Moneda, aportes.Count);
            }
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, AportesDonanteEnPrograma>>(dict);
    }
}

internal sealed class OutboxCatalogoFalso : IEscritorOutboxCatalogo
{
    public List<(Guid EventId, string EventType, object Payload)> Eventos { get; } = [];

    public Task RegistrarEventoAsync<TEvento>(
        Guid eventId,
        string eventType,
        int schemaVersion,
        TEvento payload,
        Guid correlationId,
        Guid causationId,
        DateTimeOffset occurredAtUtc,
        CancellationToken ct = default)
    {
        Eventos.Add((eventId, eventType, payload!));
        return Task.CompletedTask;
    }
}

internal sealed class IdempotenciaCatalogoEnMemoria : IRegistroIdempotenciaComandos
{
    private readonly Dictionary<Guid, OperacionConfirmadaDto> _store = [];

    public Task<OperacionConfirmadaDto?> BuscarAsync(Guid operationId, CancellationToken ct = default) =>
        Task.FromResult(_store.TryGetValue(operationId, out var res) ? res : null);

    public Task RegistrarAsync(Guid operationId, OperacionConfirmadaDto resultado, DateTimeOffset procesadoEnUtc, CancellationToken ct = default)
    {
        _store[operationId] = resultado;
        return Task.CompletedTask;
    }
}

internal sealed class UnidadTrabajoCatalogoFalsa : IUnidadTrabajoCatalogo
{
    public int Guardados { get; private set; }

    public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
    {
        Guardados++;
        return Task.FromResult(1);
    }
}

internal sealed class EjecutorConcurrenciaDirecto : IEjecutorConcurrenciaPresupuesto
{
    public Task<TResultado> EjecutarConReintentoAsync<TResultado>(
        Func<CancellationToken, Task<TResultado>> accion,
        CancellationToken ct = default) => accion(ct);
}

internal sealed class SincronizadorPresupuestoFalso : ISincronizadorPresupuestoPrograma
{
    public List<Guid> ProgramasInicializados { get; } = [];
    public List<(Guid AporteId, Guid ProgramaId, Dinero Monto)> AportesAplicados { get; } = [];

    public Task InicializarParaProgramaAsync(Programa programa, DateTimeOffset ahoraUtc, CancellationToken ct = default)
    {
        ProgramasInicializados.Add(programa.Id);
        return Task.CompletedTask;
    }

    public Task AplicarAporteIdempotenteAsync(Guid aporteId, Guid programaId, Dinero monto, DateTimeOffset ahoraUtc, CancellationToken ct = default)
    {
        AportesAplicados.Add((aporteId, programaId, monto));
        return Task.CompletedTask;
    }
}

internal sealed class ConsultorVinculoS4Falso : IConsultorVinculoReservaS4
{
    public Dictionary<Guid, ResultadoConsultaVinculoS4> Respuestas { get; } = [];

    public Task<ResultadoConsultaVinculoS4> ConsultarVinculoAsync(Guid reservaId, CancellationToken ct = default) =>
        Task.FromResult(Respuestas.TryGetValue(reservaId, out var r)
            ? r
            : new ResultadoConsultaVinculoS4(false, null, "S4 no disponible"));
}

internal sealed class SenderGrabadorS2 : ISender
{
    public List<object> ComandosEnviados { get; } = [];

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        ComandosEnviados.Add(request);
        return Task.FromResult(default(TResponse)!);
    }

    public Task Send<TRequest>(TRequest request, CancellationToken ct = default) where TRequest : IRequest
    {
        ComandosEnviados.Add(request);
        return Task.CompletedTask;
    }

    public Task<object?> Send(object request, CancellationToken ct = default)
    {
        ComandosEnviados.Add(request);
        return Task.FromResult<object?>(null);
    }

    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken ct = default) =>
        throw new NotSupportedException();
}
