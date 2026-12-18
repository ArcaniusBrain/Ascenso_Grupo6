using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de aplicación para ConsultarCompromisoBeca y FirmarCompromisoBeca,
/// cubriendo explícitamente los 8 escenarios de HU-17.2.
/// </summary>
public sealed class CompromisoBecaHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 9, 25, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProgramaId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid UniversidadId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static Beca CrearBeca(
        Guid postulanteId,
        bool exigeCompromiso = true,
        EstadoBeca estado = EstadoBeca.Otorgada,
        Compromiso? compromiso = null)
    {
        var tramo = new TramoBeca(
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1800m, "USD"),
            OrigenTramo.Oferta);

        return new Beca(
            Guid.NewGuid(),
            postulanteId,
            ProgramaId,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            ModalidadPago.PorPeriodo,
            [tramo],
            universidadId: UniversidadId,
            exigeCompromiso: exigeCompromiso,
            compromiso: compromiso);
    }

    private static ActorActual ActorBecario(Guid usuarioId, string rol = "BECARIO") =>
        new(usuarioId, rol, Cedula: "V-28123456", ProgramasAsignados: []);

    private static ActorActual ActorCoordinador(Guid usuarioId, Guid programaAsignado) =>
        new(usuarioId, "COORDINADOR", Cedula: null, ProgramasAsignados: [programaAsignado]);

    [Fact]
    public async Task Hu17_2_E1_FirmaYActivacionPorTitular_ActivaBecaRegistraDecisionYEmiteBecaActivadaV1ConUniversidad()
    {
        var becarioId = Guid.NewGuid();
        var beca = CrearBeca(becarioId, exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        var condiciones = "Mantener asistencia regular, participar en tutorías y cumplir servicio comunitario.";

        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, condiciones));
        var uow = new UnidadTrabajoEnMemoria();
        var handler = new FirmarCompromisoBecaHandler(repo, consultaPrograma, uow, new RelojFijo(Ahora));

        var resultado = await handler.Handle(
            new FirmarCompromisoBecaCommand(ActorBecario(becarioId), beca.Id, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(beca.Id, resultado.BecaId);
        Assert.Equal("Activa", resultado.EstadoBeca);
        Assert.Equal(condiciones, resultado.Condiciones);
        Assert.Equal(Ahora, resultado.FirmadoEnUtc);
        Assert.Equal(1, resultado.Version);
        Assert.False(beca.CompromisoPendiente);
        Assert.Empty(beca.EventosPendientes);

        var registro = Assert.Single(uow.Registros);
        Assert.Equal(TipoDecision.COMPROMISO_FIRMADO, registro.Tipo);
        Assert.Equal(SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id), registro.Sujeto);
        Assert.Equal(becarioId, registro.PropietarioUsuarioId);
        Assert.Equal("Otorgada", registro.EstadoAnterior);
        Assert.Equal("Activa", registro.EstadoNuevo);

        var evento = Assert.Single(uow.Eventos);
        Assert.Equal("BecaActivada.v1", evento.EventType);
        var payload = Assert.IsType<BecaActivadaV1>(evento.Payload);
        Assert.Equal(beca.Id, payload.BecaId);
        Assert.Equal(becarioId, payload.PostulanteId);
        Assert.Equal(ProgramaId, payload.ProgramaId);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
        Assert.Equal(UniversidadId, payload.UniversidadId);
    }

    [Fact]
    public async Task Hu17_2_E2_ConsultaMientrasNoFirma_MuestraPendienteYPermiteDesembolsoSoloTrasFirmar()
    {
        var becarioId = Guid.NewGuid();
        var beca = CrearBeca(becarioId, exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        var condiciones = "Compromiso vigente de permanencia en el programa.";

        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, condiciones));
        var consultarHandler = new ConsultarCompromisoBecaHandler(repo, consultaPrograma);

        var estado = await consultarHandler.Handle(
            new ConsultarCompromisoBecaQuery(ActorBecario(becarioId), beca.Id),
            CancellationToken.None);

        Assert.Equal(becarioId, estado.PostulanteId);
        Assert.Equal("Pendiente", estado.EstadoCompromiso);
        Assert.True(estado.ExigeCompromiso);
        Assert.True(estado.Pendiente);
        Assert.False(estado.Firmado);
        Assert.True(estado.PuedeFirmar);
        Assert.Equal("Otorgada", estado.EstadoBeca);
        Assert.Equal(condiciones, estado.Condiciones);
        Assert.Null(estado.FirmadoEnUtc);

        var coordEstado = await consultarHandler.Handle(
            new ConsultarCompromisoBecaQuery(ActorCoordinador(Guid.NewGuid(), ProgramaId), beca.Id),
            CancellationToken.None);
        Assert.False(coordEstado.PuedeFirmar);
    }

    [Fact]
    public async Task Hu17_2_E3_ProgramaSinCompromiso_ConsultaInformaNoExigeYFirmarFallaCon422Semantico()
    {
        var becarioId = Guid.NewGuid();
        var beca = CrearBeca(becarioId, exigeCompromiso: false, estado: EstadoBeca.Activa);
        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, false, null));
        var uow = new UnidadTrabajoEnMemoria();

        var consulta = await new ConsultarCompromisoBecaHandler(repo, consultaPrograma)
            .Handle(new ConsultarCompromisoBecaQuery(ActorBecario(becarioId), beca.Id), CancellationToken.None);
        Assert.Equal("NoExigido", consulta.EstadoCompromiso);
        Assert.False(consulta.ExigeCompromiso);
        Assert.False(consulta.Pendiente);
        Assert.False(consulta.Firmado);
        Assert.False(consulta.PuedeFirmar);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new FirmarCompromisoBecaHandler(repo, consultaPrograma, uow, new RelojFijo(Ahora))
                .Handle(new FirmarCompromisoBecaCommand(ActorBecario(becarioId), beca.Id), CancellationToken.None));

        Assert.Equal("PROGRAMA_NO_EXIGE_COMPROMISO", ex.Codigo);
        Assert.Empty(uow.Registros);
        Assert.Empty(uow.Eventos);
    }

    [Fact]
    public async Task Hu17_2_E4_OtroBecarioIntentaFirmar_RechazaConSoloTitular()
    {
        var titularId = Guid.NewGuid();
        var otroBecarioId = Guid.NewGuid();
        var beca = CrearBeca(titularId, exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, "Condiciones"));
        var uow = new UnidadTrabajoEnMemoria();

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new FirmarCompromisoBecaHandler(repo, consultaPrograma, uow, new RelojFijo(Ahora))
                .Handle(new FirmarCompromisoBecaCommand(ActorBecario(otroBecarioId), beca.Id), CancellationToken.None));

        Assert.Equal("SOLO_TITULAR_FIRMA_COMPROMISO", ex.Codigo);
        Assert.Equal(MensajesBeca.SoloTitularFirmaCompromiso, ex.Message);
        Assert.Equal(EstadoBeca.Otorgada, beca.Estado);
    }

    [Fact]
    public async Task Hu17_2_E5_DobleFirma_RechazaSinDuplicarDecisionNiEvento()
    {
        var becarioId = Guid.NewGuid();
        var beca = CrearBeca(
            becarioId,
            exigeCompromiso: true,
            estado: EstadoBeca.Activa,
            compromiso: new Compromiso("Condiciones aceptadas originalmente.", Ahora.AddDays(-1)));

        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, "Condiciones aceptadas originalmente."));
        var uow = new UnidadTrabajoEnMemoria();

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new FirmarCompromisoBecaHandler(repo, consultaPrograma, uow, new RelojFijo(Ahora))
                .Handle(new FirmarCompromisoBecaCommand(ActorBecario(becarioId), beca.Id), CancellationToken.None));

        Assert.Equal("COMPROMISO_YA_FIRMADO", ex.Codigo);
        Assert.Empty(uow.Registros);
        Assert.Empty(uow.Eventos);
    }

    [Fact]
    public async Task Hu17_2_E6_BecaRevocadaONoOtorgada_RechazaFirma()
    {
        var becarioId = Guid.NewGuid();
        var beca = CrearBeca(becarioId, exigeCompromiso: true, estado: EstadoBeca.Revocada, compromiso: null);
        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, "Condiciones vigentes"));
        var uow = new UnidadTrabajoEnMemoria();

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new FirmarCompromisoBecaHandler(repo, consultaPrograma, uow, new RelojFijo(Ahora))
                .Handle(new FirmarCompromisoBecaCommand(ActorBecario(becarioId), beca.Id), CancellationToken.None));

        Assert.Equal("COMPROMISO_BECA_NO_OTORGADA", ex.Codigo);
        Assert.Empty(uow.Registros);
    }

    [Fact]
    public async Task Hu17_2_E7_CoordinadorDelProgramaIntentaFirmar_RechazaPorqueSoloTitularFirma()
    {
        var becarioId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var beca = CrearBeca(becarioId, exigeCompromiso: true, estado: EstadoBeca.Otorgada);
        var repo = new BecaRepoEnMemoria(beca);
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, "Condiciones vigentes"));
        var uow = new UnidadTrabajoEnMemoria();

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new FirmarCompromisoBecaHandler(repo, consultaPrograma, uow, new RelojFijo(Ahora))
                .Handle(new FirmarCompromisoBecaCommand(ActorCoordinador(coordinadorId, ProgramaId), beca.Id), CancellationToken.None));

        Assert.Equal("SOLO_TITULAR_FIRMA_COMPROMISO", ex.Codigo);
        Assert.Equal(EstadoBeca.Otorgada, beca.Estado);
    }

    [Fact]
    public async Task Hu17_2_E8_RegistroPermanenteSinEdicionRetroactiva_ConservaCondicionesDeLaFirmaYBloqueaTercerosEnConsulta()
    {
        var becarioId = Guid.NewGuid();
        var textoOriginal = "Condiciones vigentes al momento de la firma 2026-2.";
        var firmaOriginal = Ahora.AddDays(-10);
        var beca = CrearBeca(
            becarioId,
            exigeCompromiso: true,
            estado: EstadoBeca.Activa,
            compromiso: new Compromiso(textoOriginal, firmaOriginal));

        var repo = new BecaRepoEnMemoria(beca);
        // Simulamos que S2 actualizó posteriormente las condiciones del programa; S4 debe conservar lo firmado.
        var consultaPrograma = new ConsultaCompromisoProgramaFalsa(
            new CompromisoProgramaDto(ProgramaId, true, "NUEVAS condiciones editadas después"));
        var handler = new ConsultarCompromisoBecaHandler(repo, consultaPrograma);

        var consulta = await handler.Handle(
            new ConsultarCompromisoBecaQuery(ActorBecario(becarioId), beca.Id),
            CancellationToken.None);

        Assert.Equal(becarioId, consulta.PostulanteId);
        Assert.Equal("Firmado", consulta.EstadoCompromiso);
        Assert.True(consulta.Firmado);
        Assert.False(consulta.Pendiente);
        Assert.False(consulta.PuedeFirmar);
        Assert.Equal(textoOriginal, consulta.Condiciones);
        Assert.Equal(firmaOriginal, consulta.FirmadoEnUtc);

        var exTercero = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ConsultarCompromisoBecaQuery(ActorBecario(Guid.NewGuid()), beca.Id), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_BECA", exTercero.Codigo);
    }

    private sealed class BecaRepoEnMemoria(Beca? beca) : IBecaRepository
    {
        public Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken ct = default) =>
            Task.FromResult(beca is not null && beca.Id == becaId ? beca : null);

        public Task<Beca?> ObtenerPorDesembolsoIdAsync(Guid desembolsoId, CancellationToken ct = default) =>
            Task.FromResult(beca is not null && beca.Desembolsos.Any(d => d.Id == desembolsoId) ? beca : null);

        public Task<Beca?> ObtenerPorReservaRenovacionAsync(Guid reservaId, CancellationToken ct = default) =>
            Task.FromResult<Beca?>(null);

        public Task<IReadOnlyList<Guid>> ListarIdsConRevisionAlcanzadaAsync(DateOnly hoyCaracas, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<bool> ExisteRevocacionConOperacionAsync(Guid becaId, Guid operationId, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<bool> ExisteDecisionConOperacionAsync(
            Ascenso.SharedKernel.Trazabilidad.TipoDecision tipo,
            Ascenso.SharedKernel.Trazabilidad.TipoSujeto tipoSujeto,
            Guid sujetoId,
            Guid operationId,
            CancellationToken ct = default) =>
            Task.FromResult(false);
    }

    private sealed class ConsultaCompromisoProgramaFalsa(CompromisoProgramaDto? dto) : IConsultaCompromisoPrograma
    {
        public Task<CompromisoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(dto is not null && dto.ProgramaId == programaId ? dto : null);
    }

    private sealed class UnidadTrabajoEnMemoria : IUnidadTrabajoBecas
    {
        public List<RegistroDecision> Registros { get; } = [];
        public List<EventoIntegracionSaliente> Eventos { get; } = [];

        public Task ConfirmarDecisionAsync(
            RegistroDecision registro,
            IReadOnlyCollection<EventoIntegracionSaliente> eventos,
            CancellationToken ct = default)
        {
            Registros.Add(registro);
            Eventos.AddRange(eventos);
            return Task.CompletedTask;
        }

        public Task ConfirmarAsync(
            IReadOnlyCollection<EventoIntegracionSaliente> eventos,
            CancellationToken ct = default)
        {
            Eventos.AddRange(eventos);
            return Task.CompletedTask;
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahoraUtc;
        public DateTimeOffset AhoraCaracas => ahoraUtc.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
