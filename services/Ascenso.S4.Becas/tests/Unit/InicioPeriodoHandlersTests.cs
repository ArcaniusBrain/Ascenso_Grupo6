using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Proceso programado del inicio de periodo: las becas Renovada vuelven a Activa (HU-38.2, HU-26.2;
/// activar-becas-renovadas-al-iniciar-periodo).
/// </summary>
public sealed class InicioPeriodoHandlersTests
{
    private static readonly DateTimeOffset Marcado = FabricaBecasPrueba.EnCaracas(2027, 1, 18, 9);

    private readonly RelojFijo _reloj = new(FabricaBecasPrueba.EnCaracas(2027, 1, 18, 9, 5));
    private readonly UnidadTrabajoEnMemoria _unidad = new();
    private readonly IniciosEnMemoria _inicios = new();
    private readonly List<Beca> _becas = [];

    [Fact]
    public async Task Beca_Renovada_Al_Iniciar_El_Periodo_Pasa_A_Activa_Con_Su_Registro_Y_Su_Evento()
    {
        var pedro = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        var inicio = _inicios.Agregar("2027-1", Marcado);

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(1, resultado.Activadas);
        Assert.Equal(EstadoBeca.Activa, pedro.Estado);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.ACTIVACION, decision.Tipo);
        Assert.Equal("Inicio del periodo 2027-1: la beca renovada vuelve a estar activa.", decision.Justificacion.Texto);
        Assert.Equal("Renovada", decision.EstadoAnterior);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Equal(pedro.Id.ToString("D"), decision.Sujeto.Id);
        Assert.Contains("\"origen\":\"INICIO_PERIODO\"", decision.DatosJson);
        var payload = Assert.IsType<BecaActivadaV1>(Assert.Single(_unidad.Eventos).Payload);
        Assert.Equal(pedro.Id, payload.BecaId);
        Assert.Equal("2027-1", payload.CodigoPeriodo);
        Assert.NotNull(inicio.CompletadoUtc);
    }

    [Fact]
    public async Task Varias_Becas_Renovadas_Generan_Un_Registro_Por_Beca()
    {
        var pedro = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        var marta = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        _inicios.Agregar("2027-1", Marcado);

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(2, resultado.Activadas);
        Assert.Equal(EstadoBeca.Activa, pedro.Estado);
        Assert.Equal(EstadoBeca.Activa, marta.Estado);
        Assert.Equal(2, _unidad.Decisiones.Count);
        Assert.Equal(
            new[] { pedro.Id.ToString("D"), marta.Id.ToString("D") }.Order(),
            _unidad.Decisiones.Select(d => d.Sujeto.Id).Order());
    }

    [Fact]
    public async Task Cambio_De_Periodo_Sin_Becas_Que_Califiquen_No_Genera_Registros()
    {
        var (activa, _) = ResolucionRenovacionTests.BecaConSolicitud();
        Agregar(activa);
        var inicio = _inicios.Agregar("2027-1", Marcado);

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(0, resultado.Activadas);
        Assert.Empty(_unidad.Decisiones);
        Assert.Empty(_unidad.Eventos);
        Assert.NotNull(inicio.CompletadoUtc);
    }

    [Fact]
    public async Task Reanudar_Un_Cambio_De_Periodo_Interrumpido_No_Duplica()
    {
        // Pedro ya pasó a Activa en la corrida interrumpida; Marta quedó Renovada.
        var pedro = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        pedro.IniciarNuevoPeriodo(new CodigoPeriodo("2027-1"), Marcado);
        pedro.LimpiarEventos();
        var versionPedro = pedro.Version;
        var marta = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        _inicios.Agregar("2027-1", Marcado);

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(1, resultado.Activadas);
        Assert.Equal(versionPedro, pedro.Version);
        Assert.Equal(EstadoBeca.Activa, marta.Estado);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(marta.Id.ToString("D"), decision.Sujeto.Id);
    }

    [Fact]
    public async Task Dos_Cambios_De_Periodo_Actual_Casi_Simultaneos_Solo_Aplican_El_Que_Quedo_Actual()
    {
        var pedro = Agregar(BecaRenovadaPara("2026-2"));
        var marta = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        var primero = _inicios.Agregar("2026-2", Marcado);
        var segundo = _inicios.Agregar("2027-1", Marcado.AddSeconds(2));

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(1, resultado.Activadas);
        Assert.Equal(1, resultado.Reemplazados);
        Assert.Equal(EstadoBeca.Renovada, pedro.Estado);
        Assert.Equal(EstadoBeca.Activa, marta.Estado);
        Assert.NotNull(primero.ReemplazadoUtc);
        Assert.Null(primero.CompletadoUtc);
        Assert.NotNull(segundo.CompletadoUtc);
    }

    [Fact]
    public async Task Inicio_Mas_Antiguo_Que_Llega_Tarde_Se_Reemplaza_Sin_Tocar_Becas()
    {
        var pedro = Agregar(BecaRenovadaPara("2026-2"));
        var aplicado = _inicios.Agregar("2027-1", Marcado.AddSeconds(2));
        aplicado.CompletadoUtc = Marcado.AddMinutes(1);
        var tardio = _inicios.Agregar("2026-2", Marcado);

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(0, resultado.Activadas);
        Assert.Equal(EstadoBeca.Renovada, pedro.Estado);
        Assert.NotNull(tardio.ReemplazadoUtc);
        Assert.Empty(_unidad.Decisiones);
    }

    [Fact]
    public async Task Conflicto_De_Concurrencia_Deja_El_Inicio_Pendiente_Para_La_Siguiente_Corrida()
    {
        var pedro = Agregar(InicioPeriodoRenovadaTests.BecaRenovada());
        var inicio = _inicios.Agregar("2027-1", Marcado);
        _unidad.SimularConflicto = true;

        var resultado = await Job().EjecutarAsync();

        Assert.Equal(1, resultado.Omitidas);
        Assert.Null(inicio.CompletadoUtc);
        Assert.Empty(_unidad.Decisiones);
    }

    private static Beca BecaRenovadaPara(string periodo)
    {
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), FabricaBecasPrueba.ProgramaIngenieria, Guid.NewGuid(), EstadoBeca.Renovada,
            Alcance.Completo, ModalidadPago.Mensual,
            [
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-1"), new Dinero(1200m, "USD"), OrigenTramo.Oferta),
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(periodo), new Dinero(1200m, "USD"), OrigenTramo.Renovacion)
            ]);
        beca.LimpiarEventos();
        return beca;
    }

    private Beca Agregar(Beca beca)
    {
        _becas.Add(beca);
        return beca;
    }

    private ProcesarInicioPeriodoJob Job() =>
        new(_inicios, new CandidatasEnMemoria(_becas), new BecaRepositoryEnMemoria([.. _becas]), _unidad, _reloj);

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; } = ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class Inicio(Guid id, string codigoPeriodo, DateTimeOffset marcadoEnUtc)
    {
        public Guid Id { get; } = id;
        public string CodigoPeriodo { get; } = codigoPeriodo;
        public DateTimeOffset MarcadoEnUtc { get; } = marcadoEnUtc;
        public DateTimeOffset? CompletadoUtc { get; set; }
        public DateTimeOffset? ReemplazadoUtc { get; set; }
    }

    private sealed class IniciosEnMemoria : IInicioPeriodoRepositorio
    {
        private readonly List<Inicio> _inicios = [];

        public Inicio Agregar(string periodo, DateTimeOffset marcado)
        {
            var inicio = new Inicio(Guid.NewGuid(), periodo, marcado);
            _inicios.Add(inicio);
            return inicio;
        }

        public Task<IReadOnlyList<InicioPeriodoPendiente>> ListarPendientesAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<InicioPeriodoPendiente>>(_inicios
                .Where(i => i.CompletadoUtc is null && i.ReemplazadoUtc is null)
                .OrderByDescending(i => i.MarcadoEnUtc)
                .Select(i => new InicioPeriodoPendiente(i.Id, i.CodigoPeriodo, i.MarcadoEnUtc))
                .ToList());

        public Task<DateTimeOffset?> ObtenerUltimoMarcadoUtcAsync(CancellationToken ct = default) =>
            Task.FromResult(_inicios.Count == 0 ? (DateTimeOffset?)null : _inicios.Max(i => i.MarcadoEnUtc));

        public Task MarcarCompletadoAsync(Guid id, DateTimeOffset ahoraUtc, CancellationToken ct = default)
        {
            _inicios.Single(i => i.Id == id).CompletadoUtc = ahoraUtc;
            return Task.CompletedTask;
        }

        public Task MarcarReemplazadoAsync(Guid id, DateTimeOffset ahoraUtc, CancellationToken ct = default)
        {
            _inicios.Single(i => i.Id == id).ReemplazadoUtc = ahoraUtc;
            return Task.CompletedTask;
        }
    }

    /// <summary>Mismo filtro que la consulta SQL: Renovada con tramo de renovación del periodo.</summary>
    private sealed class CandidatasEnMemoria(List<Beca> becas) : IConsultaInicioPeriodo
    {
        public Task<IReadOnlyList<Guid>> ListarIdsCandidatasInicioPeriodoAsync(
            string codigoPeriodo, Guid? despuesDe, int tamano, CancellationToken ct = default)
        {
            var periodo = new CodigoPeriodo(codigoPeriodo);
            return Task.FromResult<IReadOnlyList<Guid>>(becas
                .Where(b => b.Estado == EstadoBeca.Renovada)
                .Where(b => b.Tramos.Any(t => t.Periodo == periodo && t.Origen == OrigenTramo.Renovacion))
                .Select(b => b.Id)
                .Order()
                .Where(id => despuesDe is null || id.CompareTo(despuesDe.Value) > 0)
                .Take(tamano)
                .ToList());
        }
    }
}
