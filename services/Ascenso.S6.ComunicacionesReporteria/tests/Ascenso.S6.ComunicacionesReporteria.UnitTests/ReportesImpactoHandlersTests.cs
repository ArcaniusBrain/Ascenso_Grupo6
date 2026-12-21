using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consentimientos;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReportesImpacto;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class ReportesImpactoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

    // ── Consentimientos irrevocables (HU-33.2, R36) ───────────────────────────

    [Fact]
    public async Task RegistrarConsentimiento_SiNoAcepta_NoPersisteYDevuelveMensajeInformativo()
    {
        var repo = new ConsentimientoRepoFalso();
        var uow = new UnidadTrabajoComunicacionesFalsa();
        var handler = new RegistrarConsentimientoDonanteHandler(repo, uow, new RelojFijoS6(Ahora));
        var becario = new ActorSolicitudComunicaciones(Guid.NewGuid(), "BECARIO");

        var res = await handler.Handle(
            new RegistrarConsentimientoDonanteCommand(becario, Guid.NewGuid(), AceptaPresentacionIndividual: false),
            CancellationToken.None);

        Assert.False(res.Registrado);
        Assert.Null(res.Consentimiento);
        Assert.Empty(repo.Items);
        Assert.Equal(0, uow.Guardados);
    }

    [Fact]
    public async Task RegistrarConsentimiento_AceptarDosVeces_EsIdempotenteYConservaFechaOriginal()
    {
        var repo = new ConsentimientoRepoFalso();
        var uow = new UnidadTrabajoComunicacionesFalsa();
        var reloj = new RelojFijoS6(Ahora);
        var handler = new RegistrarConsentimientoDonanteHandler(repo, uow, reloj);

        var becarioId = Guid.NewGuid();
        var donanteId = Guid.NewGuid();
        var actor = new ActorSolicitudComunicaciones(becarioId, "BECARIO");

        var primero = await handler.Handle(new RegistrarConsentimientoDonanteCommand(actor, donanteId, true), CancellationToken.None);
        reloj.AhoraUtc = Ahora.AddDays(5);
        var segundo = await handler.Handle(new RegistrarConsentimientoDonanteCommand(actor, donanteId, true), CancellationToken.None);

        Assert.True(primero.Registrado);
        Assert.False(primero.YaExistia);
        Assert.True(segundo.Registrado);
        Assert.True(segundo.YaExistia);
        Assert.Equal(Ahora, segundo.Consentimiento!.AceptadoEnUtc);
        Assert.Single(repo.Items);
        Assert.Equal(1, uow.Guardados);
    }

    [Fact]
    public async Task ListarMisConsentimientos_DevuelveOrdenadosPorFechaDescendente()
    {
        var repo = new ConsentimientoRepoFalso();
        var becarioId = Guid.NewGuid();
        repo.Items.Add(ConsentimientoDonante.Aceptar(becarioId, Guid.NewGuid(), Ahora.AddDays(-2)));
        repo.Items.Add(ConsentimientoDonante.Aceptar(becarioId, Guid.NewGuid(), Ahora));

        var handler = new ListarMisConsentimientosHandler(repo);
        var lista = await handler.Handle(
            new ListarMisConsentimientosQuery(new ActorSolicitudComunicaciones(becarioId, "BECARIO")),
            CancellationToken.None);

        Assert.Equal(2, lista.Count);
        Assert.Equal(Ahora, lista[0].AceptadoEnUtc);
        Assert.All(lista, item => Assert.True(item.Irrevocable));
    }

    // ── Solicitar, procesar y consultar reportes de impacto (HU-33.1) ─────────

    [Fact]
    public async Task SolicitarReporte_PeriodoVacioOInexistenteOSinAportes_RechazaConCodigoExacto()
    {
        var proyecciones = new ProyeccionImpactoFalsa();
        var handler = new SolicitarReporteImpactoHandler(
            proyecciones, new SolicitudReporteRepoFalso(), new ColaImpactoFalsa(),
            new UnidadTrabajoComunicacionesFalsa(), new RelojFijoS6(Ahora));
        var direccion = new ActorSolicitudComunicaciones(Guid.NewGuid(), "DIRECCION");

        var exVacio = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarReporteImpactoCommand(direccion, Guid.NewGuid(), "  "), CancellationToken.None));
        Assert.Equal("PERIODO_OBLIGATORIO", exVacio.Codigo);

        var exPeriodo = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarReporteImpactoCommand(direccion, Guid.NewGuid(), "2026-2"), CancellationToken.None));
        Assert.Equal("PERIODO_NO_ENCONTRADO", exPeriodo.Codigo);

        proyecciones.Periodos.Add("2026-2");
        var exSinAportes = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarReporteImpactoCommand(direccion, Guid.NewGuid(), "2026-2"), CancellationToken.None));
        Assert.Equal("DONANTE_SIN_APORTES_EN_PERIODO", exSinAportes.Codigo);
    }

    [Fact]
    public async Task SolicitarReporte_CoordinadorSinProgramaCoincidente_RechazaAcceso()
    {
        var donanteId = Guid.NewGuid();
        var programaAjeno = Guid.NewGuid();
        var programaPropio = Guid.NewGuid();

        var proyecciones = new ProyeccionImpactoFalsa();
        proyecciones.Periodos.Add("2026-2");
        proyecciones.Aportes.Add(new AporteDonanteProyectado(donanteId, "Fundación A", programaAjeno, "Prog Ajeno", "2026-2", 5000m, "USD"));

        var handler = new SolicitarReporteImpactoHandler(
            proyecciones, new SolicitudReporteRepoFalso(), new ColaImpactoFalsa(),
            new UnidadTrabajoComunicacionesFalsa(), new RelojFijoS6(Ahora));
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", new[] { programaPropio });

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new SolicitarReporteImpactoCommand(coord, donanteId, "2026-2"), CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_REPORTES", ex.Codigo);
    }

    [Fact]
    public async Task SolicitarYProcesarReporte_FlujoCompleto_EncolaGeneraAnonimizadoYPermiteConsultaYListado()
    {
        var donanteId = Guid.NewGuid();
        var progPropio = Guid.NewGuid();
        var progOtro = Guid.NewGuid();
        var becarioConsentido = Guid.NewGuid();

        var proyecciones = new ProyeccionImpactoFalsa();
        proyecciones.Periodos.Add("2026-2");
        proyecciones.Aportes.Add(new AporteDonanteProyectado(donanteId, "Fundación Luz", progPropio, "Becas STEM", "2026-2", 8000m, "USD"));
        proyecciones.Aportes.Add(new AporteDonanteProyectado(donanteId, "Fundación Luz", progOtro, "Becas Artes", "2026-2", 3000m, "USD"));
        proyecciones.Becarios.Add(new BecarioProyectadoEntrada(becarioConsentido, progPropio, "Elena Ruiz", "V-27111222", "UCAB", "Informática", 320m, "Tres personas"));
        proyecciones.Desembolsos.Add(new DesembolsoProyectadoEntrada(progPropio, "2026-2", 2500m, "USD", EstadoDesembolsoProyectado.CONFIRMADO));
        proyecciones.Academicos.Add(new ReporteAcademicoProyectadoEntrada(becarioConsentido, progPropio, "2026-2", 18.5m, 6, 0, OrigenReporteAcademicoProyectado.API));

        var solicitudes = new SolicitudReporteRepoFalso();
        var consentimientos = new ConsentimientoRepoFalso();
        consentimientos.Items.Add(ConsentimientoDonante.Aceptar(becarioConsentido, donanteId, Ahora.AddDays(-1)));
        var cola = new ColaImpactoFalsa();
        var uow = new UnidadTrabajoComunicacionesFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", new[] { progPropio });
        var solicitar = new SolicitarReporteImpactoHandler(proyecciones, solicitudes, cola, uow, reloj);
        var procesado = new ProcesarReporteImpactoHandler(solicitudes, proyecciones, consentimientos, uow, reloj);
        var consultar = new ConsultarReporteImpactoHandler(solicitudes);
        var listar = new ListarReportesImpactoHandler(solicitudes);

        var creado = await solicitar.Handle(new SolicitarReporteImpactoCommand(coord, donanteId, "2026-2"), CancellationToken.None);
        Assert.Equal("PREPARANDO", creado.Estado);
        Assert.Contains(creado.ReporteId, cola.Encolados);

        await procesado.Handle(new ProcesarReporteImpactoCommand(creado.ReporteId), CancellationToken.None);

        // Reprocesar uno ya LISTO no hace nada
        var guardadosAntes = uow.Guardados;
        await procesado.Handle(new ProcesarReporteImpactoCommand(creado.ReporteId), CancellationToken.None);
        Assert.Equal(guardadosAntes, uow.Guardados);

        var finanzas = new ActorSolicitudComunicaciones(Guid.NewGuid(), "FINANZAS");
        var detalle = await consultar.Handle(new ConsultarReporteImpactoQuery(finanzas, creado.ReporteId), CancellationToken.None);
        Assert.Equal("LISTO", detalle.Estado);
        Assert.NotNull(detalle.Contenido);
        // Solo incluye el programa del alcance del coordinador (8000, no 11000)
        Assert.Single(detalle.Contenido.Programas);
        Assert.Equal(8000m, detalle.Contenido.TotalAportadoDonante);
        Assert.Equal(2500m, detalle.Contenido.TotalDesembolsadoConfirmado);

        var todos = await listar.Handle(new ListarReportesImpactoQuery(finanzas, donanteId, "2026-2"), CancellationToken.None);
        Assert.Single(todos);

        var exNoExiste = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            consultar.Handle(new ConsultarReporteImpactoQuery(finanzas, Guid.NewGuid()), CancellationToken.None));
        Assert.Equal("REPORTE_NO_ENCONTRADO", exNoExiste.Codigo);
    }

    [Fact]
    public async Task ProcesarReporte_SiFallaLectura_MarcaSolicitudComoFallida()
    {
        var donanteId = Guid.NewGuid();
        var solicitud = SolicitudReporteImpacto.Crear(
            donanteId, "Fundación X", new Ascenso.SharedKernel.ValueObjects.CodigoPeriodo("2026-2"),
            Guid.NewGuid(), "DIRECCION", null, Ahora);

        var solicitudes = new SolicitudReporteRepoFalso();
        solicitudes.Items.Add(solicitud);
        var proyecciones = new ProyeccionImpactoFalsa { FallarLectura = true };
        var uow = new UnidadTrabajoComunicacionesFalsa();

        var handler = new ProcesarReporteImpactoHandler(
            solicitudes, proyecciones, new ConsentimientoRepoFalso(), uow, new RelojFijoS6(Ahora));

        await handler.Handle(new ProcesarReporteImpactoCommand(solicitud.Id), CancellationToken.None);

        Assert.Equal(EstadoSolicitudReporteImpacto.FALLIDO, solicitud.Estado);
        Assert.Contains("Proyección caída", solicitud.MensajeEstado);
        Assert.Equal(1, uow.Guardados);
    }

    // ── Dobles locales ────────────────────────────────────────────────────────

    private sealed class RelojFijoS6(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class ConsentimientoRepoFalso : IConsentimientoDonanteRepository
    {
        public List<ConsentimientoDonante> Items { get; } = [];

        public Task<ConsentimientoDonante?> ObtenerPorBecarioYDonanteAsync(Guid becarioId, Guid donanteId, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(c => c.BecarioId == becarioId && c.DonanteId == donanteId));

        public Task<IReadOnlyList<ConsentimientoDonante>> ListarPorBecarioAsync(Guid becarioId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ConsentimientoDonante>>(Items.Where(c => c.BecarioId == becarioId).ToList());

        public Task<IReadOnlySet<Guid>> ObtenerBecariosConConsentimientoAsync(Guid donanteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlySet<Guid>>(Items.Where(c => c.DonanteId == donanteId).Select(c => c.BecarioId).ToHashSet());

        public Task AgregarAsync(ConsentimientoDonante consentimiento, CancellationToken ct = default)
        {
            Items.Add(consentimiento);
            return Task.CompletedTask;
        }
    }

    private sealed class SolicitudReporteRepoFalso : ISolicitudReporteImpactoRepository
    {
        public List<SolicitudReporteImpacto> Items { get; } = [];

        public Task<SolicitudReporteImpacto?> ObtenerPorIdAsync(Guid reporteId, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(s => s.Id == reporteId));

        public Task<IReadOnlyList<SolicitudReporteImpacto>> ListarAsync(Guid? donanteId = null, string? codigoPeriodo = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SolicitudReporteImpacto>>(
                Items.Where(s => (!donanteId.HasValue || s.DonanteId == donanteId)
                    && (string.IsNullOrWhiteSpace(codigoPeriodo) || s.Periodo.Valor == codigoPeriodo)).ToList());

        public Task AgregarAsync(SolicitudReporteImpacto solicitud, CancellationToken ct = default)
        {
            Items.Add(solicitud);
            return Task.CompletedTask;
        }
    }

    private sealed class ProyeccionImpactoFalsa : IRepositorioProyeccionImpacto
    {
        public bool FallarLectura { get; set; }
        public HashSet<string> Periodos { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<AporteDonanteProyectado> Aportes { get; } = [];
        public List<BecarioProyectadoEntrada> Becarios { get; } = [];
        public List<DesembolsoProyectadoEntrada> Desembolsos { get; } = [];
        public List<ReporteAcademicoProyectadoEntrada> Academicos { get; } = [];

        public Task<bool> ExistePeriodoEnCalendarioAsync(string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult(Periodos.Contains(codigoPeriodo));

        public Task<IReadOnlyList<AporteDonanteProyectado>> ObtenerAportesDonanteEnPeriodoAsync(Guid donanteId, string codigoPeriodo, CancellationToken ct = default)
        {
            if (FallarLectura)
            {
                throw new InvalidOperationException("Proyección caída temporalmente.");
            }

            return Task.FromResult<IReadOnlyList<AporteDonanteProyectado>>(
                Aportes.Where(a => a.DonanteId == donanteId && a.CodigoPeriodo == codigoPeriodo).ToList());
        }

        public Task<IReadOnlyList<BecarioProyectadoEntrada>> ObtenerBecariosDeProgramasAsync(IReadOnlyCollection<Guid> programaIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<BecarioProyectadoEntrada>>(Becarios.Where(b => programaIds.Contains(b.ProgramaId)).ToList());

        public Task<IReadOnlyList<DesembolsoProyectadoEntrada>> ObtenerDesembolsosEnPeriodoAsync(IReadOnlyCollection<Guid> programaIds, string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DesembolsoProyectadoEntrada>>(Desembolsos.Where(d => programaIds.Contains(d.ProgramaId) && d.CodigoPeriodo == codigoPeriodo).ToList());

        public Task<IReadOnlyList<ReporteAcademicoProyectadoEntrada>> ObtenerReportesAcademicosEnPeriodoAsync(IReadOnlyCollection<Guid> programaIds, string codigoPeriodo, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReporteAcademicoProyectadoEntrada>>(Academicos.Where(r => programaIds.Contains(r.ProgramaId) && r.CodigoPeriodo == codigoPeriodo).ToList());
    }

    private sealed class ColaImpactoFalsa : IColaProcesamientoReportesImpacto
    {
        public List<Guid> Encolados { get; } = [];

        public ValueTask EncolarAsync(Guid reporteId, CancellationToken ct = default)
        {
            Encolados.Add(reporteId);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class UnidadTrabajoComunicacionesFalsa : IUnidadTrabajoComunicaciones
    {
        public int Guardados { get; private set; }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }
    }
}
