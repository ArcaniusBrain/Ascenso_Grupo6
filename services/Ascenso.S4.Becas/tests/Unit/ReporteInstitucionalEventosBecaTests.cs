using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// RF-34 (HU-34.1): <c>BecaActivada.v1</c> lleva la postulación de la beca para que S6 la ubique en la universidad
/// y la carrera de la copia de la postulación.
/// </summary>
public sealed class ReporteInstitucionalEventosBecaTests
{
    private static readonly Guid UniversidadId = Guid.NewGuid();

    [Fact]
    public async Task Reanudar_PublicaBecaActivadaConLaPostulacionDeLaOferta()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var postulacionId = Guid.NewGuid();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReanudarBecaHandler(
            new BecaRepositoryEnMemoria(beca),
            unidad,
            new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10)),
            new OfertasPorIdEnMemoria(OfertaDe(beca, postulacionId)));

        await handler.Handle(
            new ReanudarBecaCommand(new ActorActual(Guid.NewGuid(), "COORDINADOR", [beca.ProgramaId]), beca.Id, "Constancia entregada"),
            CancellationToken.None);

        var payload = Assert.IsType<BecaActivadaV1>(Assert.Single(unidad.Eventos).Payload);
        Assert.Equal(postulacionId, payload.PostulacionId);
    }

    [Fact]
    public async Task ReactivarTrasPausa_PublicaBecaActivadaConLaPostulacionDeLaOferta()
    {
        var aprobacion = FabricaBecasPrueba.EnCaracas(2026, 12, 1, 9);
        var beca = FabricaBecasPrueba.Crear();
        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, null, 4, Guid.NewGuid(), aprobacion);
        beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Guid.NewGuid(), aprobacion);
        beca.LimpiarEventos();
        var postulacionId = Guid.NewGuid();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReactivarTrasPausaHandler(
            new BecaRepositoryEnMemoria(beca),
            unidad,
            new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 10)),
            new OfertasPorIdEnMemoria(OfertaDe(beca, postulacionId)));

        await handler.Handle(
            new ReactivarTrasPausaCommand(
                new ActorActual(Guid.NewGuid(), "COORDINADOR", [beca.ProgramaId]),
                beca.Id,
                ResultadoVerificacionAcademica.Favorable,
                "Reinscrito en 2027-1"),
            CancellationToken.None);

        var payload = Assert.IsType<BecaActivadaV1>(Assert.Single(unidad.Eventos).Payload);
        Assert.Equal(postulacionId, payload.PostulacionId);
    }

    [Fact]
    public async Task FirmarCompromiso_PublicaBecaActivadaConLaPostulacionDeLaOferta()
    {
        var becarioId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(),
            becarioId,
            FabricaBecasPrueba.ProgramaIngenieria,
            Guid.NewGuid(),
            EstadoBeca.Otorgada,
            Alcance.Completo,
            ModalidadPago.PorPeriodo,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1800m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadId,
            exigeCompromiso: true);
        var postulacionId = Guid.NewGuid();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new FirmarCompromisoBecaHandler(
            new BecaRepositoryEnMemoria(beca),
            new CompromisoProgramaFijo(),
            unidad,
            new RelojFijo(FabricaBecasPrueba.Ahora),
            new OfertasPorIdEnMemoria(OfertaDe(beca, postulacionId)));

        await handler.Handle(new FirmarCompromisoBecaCommand(new ActorActual(becarioId, "BECARIO"), beca.Id), CancellationToken.None);

        var payload = Assert.IsType<BecaActivadaV1>(Assert.Single(unidad.Eventos).Payload);
        Assert.Equal(postulacionId, payload.PostulacionId);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
    }

    [Fact]
    public async Task Reanudar_SinRepositorioDeOfertas_PublicaSinPostulacion()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReanudarBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10)));

        await handler.Handle(
            new ReanudarBecaCommand(new ActorActual(Guid.NewGuid(), "COORDINADOR", [beca.ProgramaId]), beca.Id, "Constancia entregada"),
            CancellationToken.None);

        Assert.Null(Assert.IsType<BecaActivadaV1>(Assert.Single(unidad.Eventos).Payload).PostulacionId);
    }

    private static Oferta OfertaDe(Beca beca, Guid postulacionId) =>
        new(
            beca.OfertaId,
            postulacionId,
            beca.PostulanteId,
            beca.ProgramaId,
            UniversidadId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            4,
            false,
            new CondicionesPermanencia(15m, 20, "Reporte semestral"),
            new FechaLimite(new DateOnly(2026, 10, 15)));

    private sealed class CompromisoProgramaFijo : IConsultaCompromisoPrograma
    {
        public Task<CompromisoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult<CompromisoProgramaDto?>(new CompromisoProgramaDto(programaId, true, "Mantener el promedio."));
    }

    private sealed class OfertasPorIdEnMemoria(params Oferta[] ofertas) : IOfertaRepository
    {
        public Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default) =>
            Task.FromResult(ofertas.FirstOrDefault(o => o.Id == ofertaId));

        public Task<Oferta?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default) => Task.FromResult<Oferta?>(null);

        public Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default) => Task.FromResult(false);

        public Task<bool> ExistePendientePorPostulacionAsync(Guid postulacionId, Guid cicloId, CancellationToken ct = default) => Task.FromResult(false);

        public Task<Oferta?> ObtenerEmitidaPorOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default) => Task.FromResult<Oferta?>(null);

        public Task<IReadOnlyList<Oferta>> ListarPendientesVencidasAsync(DateOnly fechaCorteUtcMinus4, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Oferta>>([]);

        public void Agregar(Oferta oferta)
        {
        }
    }
}
