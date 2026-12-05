using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Handlers de la suspensión y la reanudación (RF-21) con dobles de persistencia.</summary>
public sealed class GestionBecaHandlersTests
{
    private static readonly Guid CoordinadorId = Guid.NewGuid();

    private static ActorActual Coordinador(Guid? programaId = null) =>
        new(CoordinadorId, "COORDINADOR", [programaId ?? FabricaBecasPrueba.ProgramaIngenieria]);

    // ── Autorización (HU-21.1 FA-7, HU-21.2 FA-4) ─────────────────────────────

    [Fact]
    public void HU21_1_FA7_CoordinadorDeOtroPrograma_NoPuedeGestionarLaBeca()
    {
        var otroPrograma = Coordinador(Guid.NewGuid());

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(otroPrograma, FabricaBecasPrueba.ProgramaIngenieria));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
    }

    [Theory]
    [InlineData("BECARIO")]
    [InlineData("DIRECCION")]
    [InlineData("FINANZAS")]
    public void HU21_2_FA4_UsuarioSinFuncionDeCoordinacion_NoPuedeGestionarLaBeca(string rol)
    {
        var actor = new ActorActual(Guid.NewGuid(), rol, [FabricaBecasPrueba.ProgramaIngenieria]);

        Assert.False(PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(actor, FabricaBecasPrueba.ProgramaIngenieria));
        Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(actor, FabricaBecasPrueba.ProgramaIngenieria));
    }

    [Fact]
    public void SinActor_RequiereAutenticacion()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(null, FabricaBecasPrueba.ProgramaIngenieria));

        Assert.Equal("NO_AUTENTICADO", ex.Codigo);
    }

    // ── Suspender (HU-21.1) ───────────────────────────────────────────────────

    [Fact]
    public async Task HU21_1_E1_Suspender_RegistraDecisionYPublicaBecaSuspendidaConMotivo()
    {
        var beca = FabricaBecasPrueba.Crear();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new SuspenderBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        var resultado = await handler.Handle(
            new SuspenderBecaCommand(
                Coordinador(),
                beca.Id,
                "Constancia de matrícula pendiente",
                "Entregar la constancia de matrícula",
                new DateOnly(2026, 11, 15),
                Indefinida: false),
            CancellationToken.None);

        Assert.Equal("Suspendida", resultado.Estado);
        Assert.Equal(beca.Version, resultado.Version);

        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.SUSPENSION, decision.Tipo);
        Assert.Equal("Activa", decision.EstadoAnterior);
        Assert.Equal("Suspendida", decision.EstadoNuevo);
        Assert.Equal(CoordinadorId, decision.Actor.UsuarioId);
        Assert.Equal("Constancia de matrícula pendiente", decision.Justificacion.Texto);
        Assert.Equal(FabricaBecasPrueba.ProgramaIngenieria, decision.ProgramaId);
        Assert.Contains("2026-11-15", decision.DatosJson);

        var evento = Assert.Single(unidad.Eventos);
        Assert.Equal("BecaSuspendida.v1", evento.EventType);
        var payload = Assert.IsType<BecaSuspendidaV1>(evento.Payload);
        Assert.Equal(beca.PostulanteId, payload.PostulanteId);
        Assert.Equal("SUSPENSION", payload.TipoSuspension);
        Assert.Equal("Constancia de matrícula pendiente", payload.Motivo);
        Assert.Equal("Entregar la constancia de matrícula", payload.AccionRequerida);
        Assert.Equal(new DateOnly(2026, 11, 15), payload.FechaRevision);
    }

    [Fact]
    public async Task HU21_1_E5_SuspensionIndefinida_PublicaElEventoSinFechaDeRevision()
    {
        var beca = FabricaBecasPrueba.Crear();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new SuspenderBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        await handler.Handle(
            new SuspenderBecaCommand(Coordinador(), beca.Id, "Documentación incompleta", "Completar la documentación", null, Indefinida: true),
            CancellationToken.None);

        var payload = Assert.IsType<BecaSuspendidaV1>(Assert.Single(unidad.Eventos).Payload);
        Assert.Null(payload.FechaRevision);
        Assert.Equal("Documentación incompleta", payload.Motivo);
    }

    [Fact]
    public async Task HU21_1_E6_ElEventoSoloNombraAlBecarioAfectado()
    {
        var pedro = FabricaBecasPrueba.Crear();
        var lucia = FabricaBecasPrueba.Crear();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new SuspenderBecaHandler(new BecaRepositoryEnMemoria(pedro, lucia), unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        await handler.Handle(
            new SuspenderBecaCommand(Coordinador(), pedro.Id, "Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2026, 11, 15), false),
            CancellationToken.None);

        var payload = Assert.IsType<BecaSuspendidaV1>(Assert.Single(unidad.Eventos).Payload);
        Assert.Equal(pedro.PostulanteId, payload.PostulanteId);
        Assert.NotEqual(lucia.PostulanteId, payload.PostulanteId);
        Assert.Equal(EstadoBeca.Activa, lucia.Estado);
    }

    [Fact]
    public async Task HU21_1_E9_SinMotivo_NoConfirmaNada()
    {
        var beca = FabricaBecasPrueba.Crear();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new SuspenderBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new SuspenderBecaCommand(Coordinador(), beca.Id, "", "Entregar la constancia", new DateOnly(2026, 11, 15), false),
            CancellationToken.None));

        Assert.Equal("Debes indicar el motivo de la suspensión.", ex.Message);
        Assert.Empty(unidad.Decisiones);
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task Suspender_BecaInexistente_LanzaNoEncontrada()
    {
        var handler = new SuspenderBecaHandler(new BecaRepositoryEnMemoria(), new UnidadTrabajoEnMemoria(), new RelojFijo(FabricaBecasPrueba.Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new SuspenderBecaCommand(Coordinador(), Guid.NewGuid(), "Motivo", "Acción", new DateOnly(2026, 11, 15), false),
            CancellationToken.None));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public async Task HU21_1_FA7_Suspender_PorCoordinadorDeOtroPrograma_NoModificaLaBeca()
    {
        var beca = FabricaBecasPrueba.Crear();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new SuspenderBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new SuspenderBecaCommand(Coordinador(Guid.NewGuid()), beca.Id, "Motivo", "Acción", new DateOnly(2026, 11, 15), false),
            CancellationToken.None));

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Empty(unidad.Decisiones);
    }

    // ── Reanudar (HU-21.2) ────────────────────────────────────────────────────

    [Fact]
    public async Task HU21_2_E1_Reanudar_RegistraDecisionYPublicaBecaActivada()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ReanudarBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10)));

        var resultado = await handler.Handle(
            new ReanudarBecaCommand(Coordinador(), beca.Id, "Constancia entregada el 10/11/2026"),
            CancellationToken.None);

        Assert.Equal("Activa", resultado.Estado);
        var decision = Assert.Single(unidad.Decisiones);
        Assert.Equal(TipoDecision.REANUDACION, decision.Tipo);
        Assert.Equal("Suspendida", decision.EstadoAnterior);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Equal("Constancia entregada el 10/11/2026", decision.Justificacion.Texto);

        var evento = Assert.Single(unidad.Eventos);
        Assert.Equal("BecaActivada.v1", evento.EventType);
        var payload = Assert.IsType<BecaActivadaV1>(evento.Payload);
        Assert.Equal("2026-2", payload.CodigoPeriodo);
        // registrar-reporte-academico: S5 recibe la universidad de la beca (HU-24.2).
        Assert.Equal(FabricaBecasPrueba.UniversidadNorte, payload.UniversidadId);
    }

    [Fact]
    public async Task HU21_2_E6_ConflictoDeConcurrencia_IndicaQueLaBecaYaNoEstaSuspendida()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var unidad = new UnidadTrabajoEnMemoria { SimularConflicto = true };
        var handler = new ReanudarBecaHandler(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.Ahora));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => handler.Handle(
            new ReanudarBecaCommand(Coordinador(), beca.Id, "Constancia entregada"),
            CancellationToken.None));

        Assert.Equal("BECA_NO_SUSPENDIDA", ex.Codigo);
        Assert.Equal(MensajesBeca.BecaYaNoSuspendida, ex.Message);
    }

    // ── Consultas ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU21_2_E3_ConsultarAcciones_BecaEnPausaRemiteALaReactivacion()
    {
        var beca = FabricaBecasPrueba.EnPausa();
        var handler = new ConsultarAccionesBecaHandler(new BecaRepositoryEnMemoria(beca));

        var resultado = await handler.Handle(new ConsultarAccionesBecaQuery(Coordinador(), beca.Id), CancellationToken.None);

        var reanudar = resultado.Acciones.Single(a => a.Accion == "Reanudar");
        Assert.False(reanudar.Disponible);
        Assert.Equal(MensajesBeca.BecaEnPausa, reanudar.MotivoNoDisponible);
    }

    [Fact]
    public async Task HU21_1_E1_ElBecarioVeSuSuspensionVigente()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var personas = new ReferenciaPersonasEnMemoria(new() { [beca.PostulanteId] = "V-10000002" });
        var handler = new ConsultarSuspensionVigenteHandler(new BecaRepositoryEnMemoria(beca), personas);
        var pedro = new ActorActual(Guid.NewGuid(), "BECARIO", Cedula: "V-10000002");

        var resultado = await handler.Handle(new ConsultarSuspensionVigenteQuery(pedro, beca.Id), CancellationToken.None);

        Assert.Equal("Constancia de matrícula pendiente", resultado.Motivo);
        Assert.Equal("Entregar la constancia de matrícula", resultado.AccionRequerida);
        Assert.Equal(new DateOnly(2026, 11, 15), resultado.FechaRevision);
        Assert.False(resultado.Indefinida);
    }

    [Fact]
    public async Task HU21_1_E6_OtraBecaria_NoVeLaSuspensionDePedro()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var personas = new ReferenciaPersonasEnMemoria(new() { [beca.PostulanteId] = "V-10000002" });
        var handler = new ConsultarSuspensionVigenteHandler(new BecaRepositoryEnMemoria(beca), personas);
        var lucia = new ActorActual(Guid.NewGuid(), "BECARIO", Cedula: "V-10000004");

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ConsultarSuspensionVigenteQuery(lucia, beca.Id), CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_BECA", ex.Codigo);
    }

    // ── Proceso programado (HU-21.3) ──────────────────────────────────────────

    [Fact]
    public async Task HU21_3_E1_E6_Job_PublicaUnAvisoConBecarioProgramaMotivoYFecha()
    {
        var arte = Guid.NewGuid();
        var beca = FabricaBecasPrueba.Crear(programaId: arte);
        beca.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2026, 11, 15), false, FabricaBecasPrueba.Ahora);
        var unidad = new UnidadTrabajoEnMemoria();
        var job = new VigilarRevisionesSuspensionJob(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 15, 0, 30)));

        var avisos = await job.EjecutarAsync();

        Assert.Equal(1, avisos);
        var evento = Assert.Single(unidad.Eventos);
        Assert.Equal("RevisionSuspensionAlcanzada.v1", evento.EventType);
        var payload = Assert.IsType<RevisionSuspensionAlcanzadaV1>(evento.Payload);
        Assert.Equal(beca.PostulanteId, payload.PostulanteId);
        Assert.Equal(arte, payload.ProgramaId);
        Assert.Equal("Constancia de matrícula pendiente", payload.Motivo);
        Assert.Equal(new DateOnly(2026, 11, 15), payload.FechaRevision);
        Assert.Empty(unidad.Decisiones);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
    }

    [Fact]
    public async Task HU21_3_E3_Job_SuspensionIndefinida_NoPublicaAvisos()
    {
        var beca = FabricaBecasPrueba.Crear();
        beca.Suspender("Documentación incompleta", "Completar la documentación", null, true, FabricaBecasPrueba.Ahora);
        var unidad = new UnidadTrabajoEnMemoria();
        var job = new VigilarRevisionesSuspensionJob(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2027, 5, 1, 12)));

        Assert.Equal(0, await job.EjecutarAsync());
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task HU21_3_E4_Job_BecaReanudada_NoPublicaAvisos()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        beca.Reanudar("Constancia entregada el 10/11/2026", FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10));
        var unidad = new UnidadTrabajoEnMemoria();
        var job = new VigilarRevisionesSuspensionJob(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 15, 1)));

        Assert.Equal(0, await job.EjecutarAsync());
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task HU21_3_E5_Job_AntesDelDiaDeRevisionEnUtcMenos4_NoPublica()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var unidad = new UnidadTrabajoEnMemoria();
        var reloj = new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 14, 23));
        var job = new VigilarRevisionesSuspensionJob(new BecaRepositoryEnMemoria(beca), unidad, reloj);

        Assert.Equal(0, await job.EjecutarAsync());

        reloj.Actual = FabricaBecasPrueba.EnCaracas(2026, 11, 15, 0, 10);
        Assert.Equal(1, await job.EjecutarAsync());
    }

    [Fact]
    public async Task HU21_3_Job_SegundaCorrida_NoDuplicaElAviso()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var unidad = new UnidadTrabajoEnMemoria();
        var reloj = new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 15, 1));
        var job = new VigilarRevisionesSuspensionJob(new BecaRepositoryEnMemoria(beca), unidad, reloj);

        Assert.Equal(1, await job.EjecutarAsync());
        reloj.Actual = reloj.Actual.AddHours(1);
        Assert.Equal(0, await job.EjecutarAsync());
        Assert.Single(unidad.Eventos);
    }

    [Fact]
    public async Task HU21_3_Job_ConflictoDeConcurrencia_NoDetieneLaCorrida()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var unidad = new UnidadTrabajoEnMemoria { SimularConflicto = true };
        var job = new VigilarRevisionesSuspensionJob(new BecaRepositoryEnMemoria(beca), unidad, new RelojFijo(FabricaBecasPrueba.EnCaracas(2026, 11, 15, 1)));

        Assert.Equal(0, await job.EjecutarAsync());
    }
}
