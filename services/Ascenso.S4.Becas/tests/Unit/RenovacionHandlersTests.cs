using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Handlers de la ventana y la solicitud de renovación (RF-26, HU-26.1; R31 + R32).</summary>
public sealed class RenovacionHandlersTests
{
    private static readonly Guid Ingenieria = FabricaBecasPrueba.ProgramaIngenieria;
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private const string CedulaPedro = "V-10000002";

    private readonly RelojFijo _reloj = new(FabricaBecasPrueba.EnCaracas(2026, 12, 5, 10));
    private readonly VentanasEnMemoria _ventanas = new();
    private readonly OfertasEnMemoria _ofertas = new();
    private readonly ReservasRenovacionFalsas _s2 = new();
    private readonly UnidadTrabajoEnMemoria _unidad = new();

    // ── Ventana ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU26_1_E1_CoordinadorDefineLaVentana()
    {
        var dto = await new DefinirVentanaRenovacionHandler(_ventanas, _reloj).Handle(
            new DefinirVentanaRenovacionCommand(CoordinadorDe(Ingenieria), Ingenieria, "2027-1", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15)),
            default);

        Assert.Equal("2027-1", dto.CodigoPeriodo);
        Assert.Equal("ABIERTA", dto.EstadoVentana);
        Assert.Single(_ventanas.Todas);
    }

    [Fact]
    public async Task HU26_1_E2_FechasIncoherentes_NoGuarda()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new DefinirVentanaRenovacionHandler(_ventanas, _reloj).Handle(
            new DefinirVentanaRenovacionCommand(CoordinadorDe(Ingenieria), Ingenieria, "2027-1", new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 1)),
            default));

        Assert.Equal("La fecha de cierre debe ser posterior a la de apertura.", ex.Message);
        Assert.Empty(_ventanas.Todas);
    }

    [Fact]
    public async Task HU26_1_E10_VentanaYaDefinida_DevuelveLaExistente()
    {
        var existente = VentanaRenovacionTests.Ventana();
        _ventanas.Todas.Add(existente);

        var ex = await Assert.ThrowsAsync<ExcepcionVentanaYaDefinida>(() => new DefinirVentanaRenovacionHandler(_ventanas, _reloj).Handle(
            new DefinirVentanaRenovacionCommand(CoordinadorDe(Ingenieria), Ingenieria, "2027-1", new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 20)),
            default));

        Assert.Equal(existente.Id, ex.Existente.VentanaId);
        Assert.Equal(new DateOnly(2026, 12, 15), ex.Existente.Cierre);
        Assert.Single(_ventanas.Todas);
    }

    [Fact]
    public async Task CoordinadorSinElProgramaAsignado_Recibe403()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new DefinirVentanaRenovacionHandler(_ventanas, _reloj).Handle(
            new DefinirVentanaRenovacionCommand(CoordinadorDe(Guid.NewGuid()), Ingenieria, "2027-1", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15)),
            default));

        Assert.Equal("PROGRAMA_NO_ASIGNADO", ex.Codigo);
    }

    // ── Solicitud ────────────────────────────────────────────────────────────

    [Fact]
    public async Task RenovacionCubierta_NoLlamaAS2_YQuedaSinReserva()
    {
        var (beca, handler) = Preparar(duracionOriginal: 4);

        var dto = await handler.Handle(Solicitud(beca), default);

        Assert.Equal("PENDIENTE", dto.Estado);
        Assert.False(dto.ExcedeDuracionOriginal);
        Assert.Empty(_s2.Reservas);
        Assert.Null(Assert.Single(beca.SolicitudesRenovacion).ReservaId);
        var decision = Assert.Single(_unidad.Decisiones);
        Assert.Equal(TipoDecision.RENOVACION_SOLICITADA, decision.Tipo);
        var payload = Assert.IsType<RenovacionSolicitadaV1>(Assert.Single(_unidad.Eventos).Payload);
        Assert.Null(payload.ReservaId);
        Assert.Equal(1200m, payload.Monto);
    }

    [Fact]
    public async Task RenovacionQueExcede_ReservaEnS2AntesDeRegistrar()
    {
        var (beca, handler) = Preparar(duracionOriginal: 1);

        var dto = await handler.Handle(Solicitud(beca), default);

        Assert.True(dto.ExcedeDuracionOriginal);
        var reserva = Assert.Single(_s2.Reservas);
        Assert.Equal((beca.Id, "2027-1", 1200m), (reserva.BecaId, reserva.Periodo, reserva.Monto));
        Assert.Equal(_s2.UltimaReservaId, Assert.Single(beca.SolicitudesRenovacion).ReservaId);
        var payload = Assert.IsType<RenovacionSolicitadaV1>(Assert.Single(_unidad.Eventos).Payload);
        Assert.Equal(_s2.UltimaReservaId, payload.ReservaId);
    }

    [Theory]
    [InlineData(EstadoBeca.Suspendida, 5, "Solo puedes solicitar la renovación con una beca activa.")]
    [InlineData(EstadoBeca.Activa, 18, "La ventana de renovación para 2027-1 no está abierta.")]
    public async Task BecaNoActivaOVentanaCerrada_NoLlamaAS2(EstadoBeca estado, int dia, string mensaje)
    {
        var (beca, handler) = Preparar(duracionOriginal: 1, estado: estado);
        _reloj.AhoraUtc = FabricaBecasPrueba.EnCaracas(2026, 12, dia, 10);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(Solicitud(beca), default));

        Assert.Equal(mensaje, ex.Message);
        Assert.Empty(_s2.Reservas);
        Assert.Empty(beca.SolicitudesRenovacion);
    }

    [Fact]
    public async Task HU26_2_E3_ProgramaSinPresupuesto_NoRegistraLaSolicitud()
    {
        var (beca, handler) = Preparar(duracionOriginal: 1);
        _s2.SinPresupuesto = true;

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(Solicitud(beca), default));

        Assert.Equal("El programa no tiene presupuesto disponible para renovar.", ex.Message);
        Assert.Empty(beca.SolicitudesRenovacion);
        Assert.Empty(_unidad.Decisiones);
    }

    [Fact]
    public async Task ConflictoDeVersion_CompensaLaReserva()
    {
        var (beca, handler) = Preparar(duracionOriginal: 1);
        _unidad.SimularConflicto = true;

        await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() => handler.Handle(Solicitud(beca), default));

        var liberacion = Assert.Single(_s2.Liberaciones);
        Assert.Equal(_s2.UltimaReservaId, liberacion.ReservaId);
        Assert.Equal("COMPENSACION", liberacion.Motivo);
    }

    [Fact]
    public async Task ConflictoDeVersion_EnRenovacionCubierta_NoLlamaAS2()
    {
        var (beca, handler) = Preparar(duracionOriginal: 4);
        _unidad.SimularConflicto = true;

        await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() => handler.Handle(Solicitud(beca), default));

        Assert.Empty(_s2.Reservas);
        Assert.Empty(_s2.Liberaciones);
    }

    [Fact]
    public async Task ReintentoConElMismoOperationId_DevuelveLaMismaSolicitudSinSegundaReserva()
    {
        var (beca, handler) = Preparar(duracionOriginal: 1);
        var comando = Solicitud(beca);

        var primera = await handler.Handle(comando, default);
        var segunda = await handler.Handle(comando, default);

        Assert.Equal(primera.SolicitudId, segunda.SolicitudId);
        Assert.Single(_s2.Reservas);
        Assert.Single(_unidad.Decisiones);
    }

    [Fact]
    public async Task OtroBecario_NoPuedeSolicitarLaRenovacionDeUnaBecaAjena()
    {
        var (beca, handler) = Preparar(duracionOriginal: 4);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarRenovacionCommand(BecarioCon("V-99999999"), beca.Id, "2027-1", Guid.NewGuid()), default));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
        Assert.Empty(beca.SolicitudesRenovacion);
    }

    // ── Consulta del becario ─────────────────────────────────────────────────

    [Fact]
    public async Task HU26_1_E3_ProgramaSinVentana_IndicaQueNoHayVentana()
    {
        var beca = FabricaBecasPrueba.Crear(programaId: Guid.NewGuid());

        var dto = await ConsultaPara(beca).Handle(new ConsultarRenovacionBecaQuery(BecarioCon(CedulaPedro), beca.Id), default);

        Assert.Null(dto.Ventana);
        Assert.Equal("Aún no hay una ventana de renovación definida para tu programa.", dto.Mensaje);
    }

    [Fact]
    public async Task HU26_1_E9_BecarioDeOtroPrograma_NoVeLaVentanaDeIngenieria()
    {
        _ventanas.Todas.Add(VentanaRenovacionTests.Ventana());
        var becaSalud = FabricaBecasPrueba.Crear(programaId: Guid.NewGuid());

        var dto = await ConsultaPara(becaSalud).Handle(new ConsultarRenovacionBecaQuery(BecarioCon(CedulaPedro), becaSalud.Id), default);

        Assert.Null(dto.Ventana);
        Assert.Null(dto.Solicitud);
    }

    [Fact]
    public async Task BecarioDeIngenieria_VeLaVentanaAbiertaDeSuPrograma()
    {
        _ventanas.Todas.Add(VentanaRenovacionTests.Ventana());
        var beca = FabricaBecasPrueba.Crear();

        var dto = await ConsultaPara(beca).Handle(new ConsultarRenovacionBecaQuery(BecarioCon(CedulaPedro), beca.Id), default);

        Assert.Equal("ABIERTA", dto.Ventana!.EstadoVentana);
        Assert.Equal("2027-1", dto.Ventana.CodigoPeriodo);
    }

    // ── Vínculo ADR-26 ───────────────────────────────────────────────────────

    [Fact]
    public async Task VinculoDeReservaDeRenovacion_ExisteYApuntaALaSolicitud()
    {
        var (beca, handler) = Preparar(duracionOriginal: 1);
        var dto = await handler.Handle(Solicitud(beca), default);
        var vinculo = new ConsultarVinculoReservaHandler(_ofertas, new BecaRepositoryEnMemoria(beca), _reloj);

        var conocido = await vinculo.Handle(new ConsultarVinculoReservaQuery(_s2.UltimaReservaId), default);
        var desconocido = await vinculo.Handle(new ConsultarVinculoReservaQuery(Guid.NewGuid()), default);

        Assert.True(conocido.ExisteVinculo);
        Assert.Equal("SOLICITUD_RENOVACION", conocido.TipoVinculo);
        Assert.Equal(dto.SolicitudId, conocido.RecursoId);
        Assert.False(desconocido.ExisteVinculo);
        Assert.Equal("NINGUNO", desconocido.TipoVinculo);
    }

    // ── Apoyo ────────────────────────────────────────────────────────────────

    private (Beca Beca, SolicitarRenovacionHandler Handler) Preparar(int duracionOriginal, EstadoBeca estado = EstadoBeca.Activa)
    {
        var beca = FabricaBecasPrueba.Crear(estado);
        _ventanas.Todas.Add(VentanaRenovacionTests.Ventana());
        _ofertas.Duraciones[beca.OfertaId] = duracionOriginal;

        var handler = new SolicitarRenovacionHandler(
            new BecaRepositoryEnMemoria(beca),
            _ventanas,
            _ofertas,
            new ReferenciaPersonasEnMemoria(new Dictionary<Guid, string> { [beca.PostulanteId] = CedulaPedro }),
            _s2,
            _unidad,
            _reloj);

        return (beca, handler);
    }

    private ConsultarRenovacionBecaHandler ConsultaPara(Beca beca) =>
        new(
            new BecaRepositoryEnMemoria(beca),
            _ventanas,
            new ReferenciaPersonasEnMemoria(new Dictionary<Guid, string> { [beca.PostulanteId] = CedulaPedro }),
            _reloj);

    private static SolicitarRenovacionCommand Solicitud(Beca beca) =>
        new(BecarioCon(CedulaPedro), beca.Id, "2027-1", Guid.NewGuid());

    private static ActorActual CoordinadorDe(Guid programaId) => new(Coordinador, "COORDINADOR", [programaId]);

    private static ActorActual BecarioCon(string cedula) => new(Guid.NewGuid(), "BECARIO", null, cedula);

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class VentanasEnMemoria : IVentanaRenovacionRepository
    {
        public List<VentanaRenovacion> Todas { get; } = [];

        public Task<VentanaRenovacion?> ObtenerPorIdAsync(Guid ventanaId, CancellationToken ct = default) =>
            Task.FromResult(Todas.FirstOrDefault(v => v.Id == ventanaId));

        public Task<VentanaRenovacion?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
            Task.FromResult(Todas.FirstOrDefault(v => v.ProgramaId == programaId && v.Periodo == periodo));

        public Task<VentanaRenovacion?> ObtenerVigenteDelProgramaAsync(Guid programaId, DateTimeOffset ahoraUtc, CancellationToken ct = default) =>
            Task.FromResult(VentanaRenovacion.ElegirVigente(Todas.Where(v => v.ProgramaId == programaId), ahoraUtc));

        public Task GuardarNuevaAsync(VentanaRenovacion ventana, CancellationToken ct = default)
        {
            Todas.Add(ventana);
            return Task.CompletedTask;
        }
    }

    private sealed class OfertasEnMemoria : IOfertaRepository
    {
        public Dictionary<Guid, int> Duraciones { get; } = [];

        public Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default) =>
            Task.FromResult(Duraciones.TryGetValue(ofertaId, out var duracion) ? CrearOferta(ofertaId, duracion) : null);

        public Task<Oferta?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default) =>
            Task.FromResult<Oferta?>(null);

        public Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<bool> ExistePendientePorPostulacionAsync(Guid postulacionId, Guid cicloId, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<Oferta?> ObtenerEmitidaPorOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default) =>
            Task.FromResult<Oferta?>(null);

        public Task<IReadOnlyList<Oferta>> ListarPendientesVencidasAsync(DateOnly fechaCorteUtcMinus4, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Oferta>>([]);

        public void Agregar(Oferta oferta)
        {
        }

        private static Oferta CrearOferta(Guid id, int duracion) =>
            new(
                id,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Ingenieria,
                FabricaBecasPrueba.UniversidadNorte,
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CodigoPeriodo("2026-2"),
                new Dinero(1200m, "USD"),
                duracion,
                exigeCompromiso: false,
                new CondicionesPermanencia(14m, 0, null),
                new FechaLimite(new DateOnly(2026, 9, 30)),
                estado: EstadoOferta.Aceptada);
    }

    private sealed class ReservasRenovacionFalsas : IClienteReservasS2
    {
        public List<(Guid BecaId, string Periodo, decimal Monto, Guid OperationId)> Reservas { get; } = [];
        public List<(Guid ReservaId, string Motivo)> Liberaciones { get; } = [];
        public bool SinPresupuesto { get; set; }
        public Guid UltimaReservaId { get; private set; }
        private readonly Dictionary<Guid, Guid> _porOperacion = [];

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId,
            Guid becaId,
            string codigoPeriodo,
            decimal monto,
            string moneda,
            Guid operationId,
            CancellationToken ct = default)
        {
            if (SinPresupuesto)
            {
                throw new ExcepcionDeDominio(MensajesBeca.ProgramaSinPresupuestoParaRenovar, "PRESUPUESTO_RENOVACION_INSUFICIENTE");
            }

            if (!_porOperacion.TryGetValue(operationId, out var reservaId))
            {
                reservaId = Guid.NewGuid();
                _porOperacion[operationId] = reservaId;
                Reservas.Add((becaId, codigoPeriodo, monto, operationId));
            }

            UltimaReservaId = reservaId;
            return Task.FromResult(new ResultadoReservaS2(reservaId, "RESERVADA", monto, 1, moneda));
        }

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId,
            Guid postulacionId,
            Guid cicloId,
            Guid operationId,
            string? codigoPeriodo,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<ResultadoReservaS2> LiberarReservaAsync(Guid reservaId, Guid operationId, string motivo, CancellationToken ct = default)
        {
            Liberaciones.Add((reservaId, motivo));
            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 1, "USD"));
        }
    }
}
