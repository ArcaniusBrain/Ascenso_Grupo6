using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Handlers, consultas y proceso programado de la pausa (RF-27: HU-27.1, HU-27.2) con dobles de persistencia.</summary>
public sealed class PausaBecaHandlersTests
{
    private const string CedulaPedro = "V-12345678";
    private static readonly Guid PedroUsuarioId = Guid.NewGuid();
    private static readonly Guid CoordinadorId = Guid.NewGuid();
    private static readonly DateTimeOffset Aprobacion = FabricaBecasPrueba.EnCaracas(2026, 12, 1, 9);

    private static ActorActual Pedro() => new(PedroUsuarioId, "BECARIO", Cedula: CedulaPedro);

    private static ActorActual Coordinador(Guid? programaId = null) =>
        new(CoordinadorId, "COORDINADOR", [programaId ?? FabricaBecasPrueba.ProgramaIngenieria]);

    // ── Autorización ────────────────────────────────────────────────────────

    [Fact]
    public void Autorizacion_BecarioTitular_PuedeSolicitar()
    {
        PoliticaAutorizacionGestionBeca.ExigirBecarioDueno(Pedro(), CedulaPedro);
    }

    [Fact]
    public void Autorizacion_OtroBecario_NoVeLaBecaAjena()
    {
        var lucia = new ActorActual(Guid.NewGuid(), "BECARIO", Cedula: "V-87654321");

        var ex = Assert.Throws<ExcepcionDeDominio>(() => PoliticaAutorizacionGestionBeca.ExigirBecarioDueno(lucia, CedulaPedro));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public void Autorizacion_CoordinadorSinProgramas_NoListaPausas()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionGestionBeca.ExigirProgramasCoordinados(new ActorActual(CoordinadorId, "COORDINADOR", [])));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
    }

    // ── HU-27.1 · Solicitud ─────────────────────────────────────────────────

    [Fact]
    public async Task HU27_1_E1_Solicitar_RegistraPausaSolicitadaSinLaExplicacion()
    {
        var beca = FabricaBecasPrueba.Crear();
        var (handler, unidad) = SolicitarHandler(beca, maxima: 4);

        var resultado = await handler.Handle(
            new SolicitarPausaCommand(Pedro(), beca.Id, MotivoPausa.LicenciaMedica, 3, "Reposo por cirugía de rodilla"),
            CancellationToken.None);

        Assert.Equal("PENDIENTE", resultado.Estado);
        Assert.Equal("Activa", resultado.EstadoBeca);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.PAUSA, decision.Tipo);
        Assert.Equal(PedroUsuarioId, decision.Actor.UsuarioId);
        Assert.Equal(PedroUsuarioId, decision.PropietarioUsuarioId);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Contains("\"fase\":\"SOLICITADA\"", decision.DatosJson);
        Assert.DoesNotContain("rodilla", decision.DatosJson);
        Assert.DoesNotContain("rodilla", decision.Justificacion.Texto);
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task HU27_1_E2_SuperaLaMaxima_NoRegistraNada()
    {
        var beca = FabricaBecasPrueba.Crear();
        var (handler, unidad) = SolicitarHandler(beca, maxima: 4);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new SolicitarPausaCommand(Pedro(), beca.Id, MotivoPausa.LicenciaMedica, 6, null),
            CancellationToken.None));

        Assert.Equal("La pausa no puede superar la duración máxima del programa (4 meses).", ex.Message);
        Assert.Empty(unidad.Decisiones);
    }

    [Fact]
    public async Task D5_ProgramaSinDuracionMaximaRecibida_NoRegistraNada()
    {
        var beca = FabricaBecasPrueba.Crear();
        var (handler, unidad) = SolicitarHandler(beca, maxima: null);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new SolicitarPausaCommand(Pedro(), beca.Id, MotivoPausa.LicenciaMedica, 3, null),
            CancellationToken.None));

        Assert.Equal("PAUSA_SIN_DURACION_MAXIMA", ex.Codigo);
        Assert.Empty(unidad.Decisiones);
    }

    [Fact]
    public async Task Autorizacion_OtroBecarioIntentaSolicitar_NoSeRegistra()
    {
        var beca = FabricaBecasPrueba.Crear();
        var (handler, unidad) = SolicitarHandler(beca, maxima: 4);
        var lucia = new ActorActual(Guid.NewGuid(), "BECARIO", Cedula: "V-87654321");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new SolicitarPausaCommand(lucia, beca.Id, MotivoPausa.LicenciaMedica, 3, null),
            CancellationToken.None));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
        Assert.Empty(beca.SolicitudesPausa);
        Assert.Empty(unidad.Decisiones);
    }

    // ── HU-27.1 · Resolución ────────────────────────────────────────────────

    [Fact]
    public async Task HU27_1_E4_Aprobar_RegistraPausaAprobadaYAvisaAlBecarioConElMotivo()
    {
        var (beca, solicitud) = ConSolicitud();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ResolverSolicitudPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var resultado = await handler.Handle(
            new ResolverSolicitudPausaCommand(Coordinador(), beca.Id, solicitud.Id, DecisionSolicitudPausa.Aprobar, "Constancia médica recibida"),
            CancellationToken.None);

        Assert.Equal("Suspendida", resultado.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.PAUSA, decision.Tipo);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Suspendida", decision.EstadoNuevo);
        Assert.Equal(PedroUsuarioId, decision.PropietarioUsuarioId);
        Assert.Contains("\"fase\":\"APROBADA\"", decision.DatosJson);

        // Aviso al becario de la decisión (HU-27.1 paso 9, R26): BecaSuspendida.v1 con tipo PAUSA y motivo "Pausa".
        var evento = Assert.Single(unidad.Eventos);
        Assert.Equal("BecaSuspendida.v1", evento.EventType);
        var payload = Assert.IsType<BecaSuspendidaV1>(evento.Payload);
        Assert.Equal("PAUSA", payload.TipoSuspension);
        Assert.Equal("Pausa", payload.Motivo);
        Assert.Equal(new DateOnly(2027, 3, 1), payload.FechaRevision);
        Assert.Equal(beca.PostulanteId, payload.PostulanteId);
    }

    [Fact]
    public async Task HU27_1_E6_Rechazar_RegistraElRechazoSinCambiarLaBeca()
    {
        var (beca, solicitud) = ConSolicitud();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ResolverSolicitudPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var resultado = await handler.Handle(
            new ResolverSolicitudPausaCommand(
                Coordinador(), beca.Id, solicitud.Id, DecisionSolicitudPausa.Rechazar, "No presenta autorización de la universidad"),
            CancellationToken.None);

        Assert.Equal("Activa", resultado.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.PAUSA, decision.Tipo);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Equal("No presenta autorización de la universidad", decision.Justificacion.Texto);
        Assert.Contains("\"fase\":\"RECHAZADA\"", decision.DatosJson);
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task HU27_1_E10_SinJustificacion_NoRegistraLaDecision()
    {
        var (beca, solicitud) = ConSolicitud();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ResolverSolicitudPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ResolverSolicitudPausaCommand(Coordinador(), beca.Id, solicitud.Id, DecisionSolicitudPausa.Aprobar, null),
            CancellationToken.None));

        Assert.Equal("Justifica la decisión sobre la pausa.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Empty(unidad.Decisiones);
    }

    [Fact]
    public async Task HU27_1_E11_BecaYaNoActiva_NoAplicaLaPausa()
    {
        var (beca, solicitud) = ConSolicitud();
        beca.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2027, 1, 10), false, Aprobacion);
        beca.LimpiarEventos();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ResolverSolicitudPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ResolverSolicitudPausaCommand(Coordinador(), beca.Id, solicitud.Id, DecisionSolicitudPausa.Aprobar, "Constancia médica recibida"),
            CancellationToken.None));

        Assert.Equal("PAUSA_BECA_YA_NO_ACTIVA", ex.Codigo);
        Assert.Equal(TipoSuspension.Suspension, beca.SuspensionVigente!.Tipo);
        Assert.Empty(unidad.Decisiones);
    }

    [Fact]
    public async Task Autorizacion_CoordinadorDeOtroPrograma_NoResuelve()
    {
        var (beca, solicitud) = ConSolicitud();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ResolverSolicitudPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ResolverSolicitudPausaCommand(
                Coordinador(Guid.NewGuid()), beca.Id, solicitud.Id, DecisionSolicitudPausa.Aprobar, "Constancia médica recibida"),
            CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Empty(unidad.Decisiones);
    }

    // ── HU-27.2 · Reactivación ──────────────────────────────────────────────

    [Fact]
    public async Task HU27_2_E1_ReactivarFavorable_RegistraReactivacionYPublicaBecaActivada()
    {
        var beca = EnPausa();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReactivarTrasPausaHandler(
            new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 10)));

        var resultado = await handler.Handle(
            new ReactivarTrasPausaCommand(Coordinador(), beca.Id, ResultadoVerificacionAcademica.Favorable, "Reinscrito en 2027-1"),
            CancellationToken.None);

        Assert.Equal("Activa", resultado.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.REACTIVACION, decision.Tipo);
        Assert.Equal("Suspendida", decision.EstadoAnterior);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Equal(PedroUsuarioId, decision.PropietarioUsuarioId);
        Assert.Contains("\"resultado\":\"FAVORABLE\"", decision.DatosJson);
        var evento = Assert.Single(unidad.Eventos);
        Assert.Equal("BecaActivada.v1", evento.EventType);
        Assert.IsType<BecaActivadaV1>(evento.Payload);
    }

    [Fact]
    public async Task HU27_2_E2_SinVerificacion_NoRegistraNada()
    {
        var beca = EnPausa();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReactivarTrasPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ReactivarTrasPausaCommand(Coordinador(), beca.Id, null, "Reinscrito en 2027-1"),
            CancellationToken.None));

        Assert.Equal("Debes verificar el estatus académico antes de reactivar.", ex.Message);
        Assert.Empty(unidad.Decisiones);
    }

    [Fact]
    public async Task HU27_2_E3_VerificacionNoFavorable_QuedaRegistradaYLaBecaSigueSuspendida()
    {
        var beca = EnPausa();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReactivarTrasPausaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(Aprobacion));

        var resultado = await handler.Handle(
            new ReactivarTrasPausaCommand(Coordinador(), beca.Id, ResultadoVerificacionAcademica.NoFavorable, "Sin matrícula vigente"),
            CancellationToken.None);

        Assert.Equal("Suspendida", resultado.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.REACTIVACION, decision.Tipo);
        Assert.Equal("Suspendida", decision.EstadoNuevo);
        Assert.Equal("Sin matrícula vigente", decision.Justificacion.Texto);
        Assert.Contains("\"resultado\":\"NO_FAVORABLE\"", decision.DatosJson);
        Assert.Empty(unidad.Eventos);
    }

    // ── Consultas ───────────────────────────────────────────────────────────

    [Fact]
    public async Task ConsultarPausas_BecarioTitularVeSusSolicitudesYLaPausaVigente()
    {
        var beca = EnPausa();
        var handler = new ConsultarPausasBecaHandler(new BecaRepositoryEnMemoria(beca), Personas(beca));

        var dto = await handler.Handle(new ConsultarPausasBecaQuery(Pedro(), beca.Id), CancellationToken.None);

        Assert.Equal(new DateOnly(2027, 3, 1), dto.PausaVigente!.FechaVencimiento);
        var solicitud = Assert.Single(dto.Solicitudes);
        Assert.Equal("APROBADA", solicitud.Estado);
        Assert.Equal("LICENCIA_MEDICA", solicitud.Motivo);
    }

    [Fact]
    public async Task HU27_2_E4_E5_ListarBecasEnPausa_SoloDeLosProgramasDelCoordinador()
    {
        var consulta = new ConsultaPausasEnMemoria();
        var handler = new ListarBecasEnPausaHandler(consulta);

        await handler.Handle(new ListarBecasEnPausaQuery(Coordinador()), CancellationToken.None);

        Assert.Equal([FabricaBecasPrueba.ProgramaIngenieria], consulta.ProgramasConsultados);
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ListarBecasEnPausaQuery(Pedro()), CancellationToken.None));
    }

    // ── HU-27.2 · Proceso programado ────────────────────────────────────────

    [Fact]
    public async Task HU27_2_E8_ElDiaDelVencimiento_AvisaUnaSolaVezAlCoordinador()
    {
        var beca = EnPausa();
        var unidad = new UnidadTrabajoEnMemoria();
        var reloj = new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 0, 5));
        var job = new VigilarPausasJob(new ConsultaPausasEnMemoria(beca), new BecaRepositoryEnMemoria(beca), unidad, reloj);

        var primera = await job.EjecutarAsync();
        var segunda = await job.EjecutarAsync();

        Assert.Equal(new ResultadoVigilanciaPausas(1, 0), primera);
        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), segunda);
        var evento = Assert.Single(unidad.Eventos);
        var payload = Assert.IsType<RevisionSuspensionAlcanzadaV1>(evento.Payload);
        Assert.Equal("PAUSA", payload.TipoSuspension);
        Assert.Equal(beca.ProgramaId, payload.ProgramaId);
        Assert.Equal(new DateOnly(2027, 3, 1), payload.FechaRevision);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
    }

    [Fact]
    public async Task HU27_2_E7_PasadoElDiaDelVencimiento_LaBecaQuedaInactiva()
    {
        var beca = EnPausa();
        var unidad = new UnidadTrabajoEnMemoria();
        var reloj = new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 3, 2, 0, 5));
        var job = new VigilarPausasJob(new ConsultaPausasEnMemoria(beca), new BecaRepositoryEnMemoria(beca), unidad, reloj);

        var resultado = await job.EjecutarAsync();
        var segunda = await job.EjecutarAsync();

        Assert.Equal(new ResultadoVigilanciaPausas(0, 1), resultado);
        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), segunda);
        Assert.Equal(EstadoBeca.Inactiva, beca.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.INACTIVACION, decision.Tipo);
        Assert.True(decision.Actor.EsSistema);
        Assert.Equal("Suspendida", decision.EstadoAnterior);
        Assert.Equal("Inactiva", decision.EstadoNuevo);
        var payload = Assert.IsType<BecaInactivadaV1>(Assert.Single(unidad.Eventos).Payload);
        Assert.Equal("PAUSA_VENCIDA", payload.Motivo);
    }

    [Fact]
    public async Task HU27_2_BecaReactivadaAntesDelVencimiento_NiAvisoNiInactivacion()
    {
        var beca = EnPausa();
        beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito", FabricaBecasPrueba.EnCaracas(2027, 2, 10, 9));
        var unidad = new UnidadTrabajoEnMemoria();
        var job = new VigilarPausasJob(
            new ConsultaPausasEnMemoria(beca), new BecaRepositoryEnMemoria(beca), unidad,
            new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 3, 2, 1)));

        var resultado = await job.EjecutarAsync();

        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), resultado);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task Concurrencia_ElJobOmiteLaBecaModificadaALaVez()
    {
        var beca = EnPausa();
        var unidad = new UnidadTrabajoEnMemoria { SimularConflicto = true };
        var job = new VigilarPausasJob(
            new ConsultaPausasEnMemoria(beca), new BecaRepositoryEnMemoria(beca), unidad,
            new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 3, 2, 1)));

        var resultado = await job.EjecutarAsync();

        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), resultado);
    }

    // ── Auxiliares ──────────────────────────────────────────────────────────

    private static (SolicitarPausaHandler Handler, UnidadTrabajoEnMemoria Unidad) SolicitarHandler(Beca beca, int? maxima)
    {
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new SolicitarPausaHandler(
            new BecaRepositoryEnMemoria(beca),
            Personas(beca),
            new DuracionMaxPausaFija(maxima),
            unidad,
            new RelojFijo(Aprobacion));
        return (handler, unidad);
    }

    private static ReferenciaPersonasEnMemoria Personas(Beca beca) => new(new Dictionary<Guid, string> { [beca.PostulanteId] = CedulaPedro });

    private static (Beca Beca, SolicitudPausa Solicitud) ConSolicitud()
    {
        var beca = FabricaBecasPrueba.Crear();
        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, null, 4, PedroUsuarioId, Aprobacion);
        beca.LimpiarEventos();
        return (beca, solicitud);
    }

    /// <summary>Pausa de 3 meses aprobada el 01/12/2026 que vence el 01/03/2027.</summary>
    private static Beca EnPausa()
    {
        var (beca, solicitud) = ConSolicitud();
        beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", CoordinadorId, Aprobacion);
        beca.LimpiarEventos();
        return beca;
    }
}

internal sealed class DuracionMaxPausaFija(int? maxima) : IConsultaDuracionMaxPausa
{
    public Task<int?> ObtenerAsync(Guid programaId, CancellationToken ct = default) => Task.FromResult(maxima);
}

internal sealed class ConsultaPausasEnMemoria(params Beca[] becas) : IConsultaPausasBeca
{
    public IReadOnlyCollection<Guid>? ProgramasConsultados { get; private set; }

    public Task<IReadOnlyList<Guid>> ListarIdsConPausaPorAvisarOVencidaAsync(DateOnly hoyCaracas, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(becas
            .Where(b => b.EnPausa && b.SuspensionVigente!.FechaRevision <= hoyCaracas)
            .Select(b => b.Id)
            .ToList());

    public Task<IReadOnlyList<SolicitudPausaPendienteDto>> ListarSolicitudesPendientesAsync(
        IReadOnlyCollection<Guid> programas,
        CancellationToken ct = default)
    {
        ProgramasConsultados = programas;
        return Task.FromResult<IReadOnlyList<SolicitudPausaPendienteDto>>([]);
    }

    public Task<IReadOnlyList<BecaEnPausaDto>> ListarBecasEnPausaAsync(
        IReadOnlyCollection<Guid> programas,
        CancellationToken ct = default)
    {
        ProgramasConsultados = programas;
        return Task.FromResult<IReadOnlyList<BecaEnPausaDto>>([]);
    }
}
