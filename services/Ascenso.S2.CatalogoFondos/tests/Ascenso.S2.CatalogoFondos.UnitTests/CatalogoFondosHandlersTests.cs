using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Calendario;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Donantes;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Presupuesto;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Universidades;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S2.CatalogoFondos.UnitTests;

public sealed class CatalogoFondosHandlersTests
{
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
    private static readonly ActorSolicitudCatalogo Direccion = new(Guid.NewGuid(), "DIRECCION");
    private static readonly ActorSolicitudCatalogo Finanzas = new(Guid.NewGuid(), "FINANZAS");
    private static readonly ActorSolicitudCatalogo Becario = new(Guid.NewGuid(), "BECARIO");

    // ── Calendario académico (RF-38) ──────────────────────────────────────────

    [Fact]
    public async Task AbrirYMarcarPeriodoActual_EmiteOutboxYEsIdempotentePorOperationId()
    {
        var calRepo = new CalendarioRepoEnMemoria();
        var outbox = new OutboxCatalogoFalso();
        var idemp = new IdempotenciaCatalogoEnMemoria();
        var uow = new UnidadTrabajoCatalogoFalsa();
        var reloj = new RelojPruebaS2(BaseUtc);

        var abrir = new AbrirPeriodoHandler(calRepo, outbox, uow, reloj);
        var p1 = await abrir.Handle(new AbrirPeriodoCommand(Direccion, "2026-2"), CancellationToken.None);
        Assert.Equal("2026-2", p1.Codigo);
        Assert.Contains(outbox.Eventos, e => e.EventType == AbrirPeriodoHandler.NombreEventoIntegracion);

        var marcar = new MarcarPeriodoActualHandler(calRepo, outbox, idemp, uow, reloj);
        var opId = Guid.NewGuid();
        var conf1 = await marcar.Handle(new MarcarPeriodoActualCommand(Direccion, "2026-2", opId), CancellationToken.None);
        var confDup = await marcar.Handle(new MarcarPeriodoActualCommand(Direccion, "2026-2", opId), CancellationToken.None);

        Assert.Equal("ACTUALIZADO", conf1.Estado);
        Assert.Equal(conf1, confDup);
        Assert.Single(outbox.Eventos, e => e.EventType == MarcarPeriodoActualHandler.NombreEventoIntegracion);

        // Repetir con otro operationId sobre el mismo periodo ya actual -> SIN_CAMBIOS y sin duplicar evento
        var sinCambios = await marcar.Handle(new MarcarPeriodoActualCommand(Direccion, "2026-2", Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("SIN_CAMBIOS", sinCambios.Estado);
        Assert.Single(outbox.Eventos, e => e.EventType == MarcarPeriodoActualHandler.NombreEventoIntegracion);

        // Cerrar periodo actual sin reemplazarlo falla; al abrir/marcar 2027-1 como actual, 2026-2 sí se cierra
        var cerrar = new CerrarPeriodoHandler(calRepo, uow);
        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cerrar.Handle(new CerrarPeriodoCommand(Direccion, "2026-2"), CancellationToken.None));

        await abrir.Handle(new AbrirPeriodoCommand(Direccion, "2027-1"), CancellationToken.None);
        await marcar.Handle(new MarcarPeriodoActualCommand(Direccion, "2027-1", Guid.NewGuid()), CancellationToken.None);
        var cerrado = await cerrar.Handle(new CerrarPeriodoCommand(Direccion, "2026-2"), CancellationToken.None);
        Assert.Equal("CERRADO", cerrado.Estado);

        await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            abrir.Handle(new AbrirPeriodoCommand(Becario, "2027-1"), CancellationToken.None));
    }

    // ── Programas, condiciones, compromiso y política de consecuencias ────────

    [Fact]
    public async Task CrearYConfigurarPrograma_ValidaPeriodosPublicaOutboxYControlaDuplicados()
    {
        var calRepo = new CalendarioRepoEnMemoria();
        var progRepo = new ProgramaRepoEnMemoria();
        var univRepo = new UniversidadRepoEnMemoria();
        var donRepo = new DonanteRepoEnMemoria();
        var consultorDon = new ConsultorDonantesEnMemoria(donRepo);
        var outbox = new OutboxCatalogoFalso();
        var sinc = new SincronizadorPresupuestoFalso();
        var uow = new UnidadTrabajoCatalogoFalsa();
        var reloj = new RelojPruebaS2(BaseUtc);

        var crear = new CrearProgramaHandler(progRepo, calRepo, uow, reloj, sinc);

        // Sin periodos registrados -> error explícito
        var exSinPeriodos = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            crear.Handle(new CrearProgramaCommand(Direccion, "Beca Excelencia", "2026-2", 20, 4, 1500m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.PARCIAL), CancellationToken.None));
        Assert.Equal("SIN_PERIODOS_REGISTRADOS", exSinPeriodos.Codigo);

        // Con periodo abierto -> crea programa e inicializa presupuesto
        var cal = CalendarioAcademico.CrearInstitucional();
        cal.AbrirPeriodo("2026-2", BaseUtc);
        calRepo.Institucional = cal;

        var creado = await crear.Handle(
            new CrearProgramaCommand(Direccion, "Beca Excelencia", "2026-2", 20, 4, 1500m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.PARCIAL),
            CancellationToken.None);

        Assert.Equal("Beca Excelencia", creado.Nombre);
        Assert.Contains(creado.Id, sinc.ProgramasInicializados);

        // Duplicado -> PROGRAMA_DUPLICADO
        var exDup = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            crear.Handle(new CrearProgramaCommand(Direccion, "beca excelencia", "2026-2", 10, 2, 1000m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.PARCIAL), CancellationToken.None));
        Assert.Equal("PROGRAMA_DUPLICADO", exDup.Codigo);

        // Actualizar configuración base
        var actualizar = new ActualizarConfiguracionBaseProgramaHandler(progRepo, uow);
        var act = await actualizar.Handle(
            new ActualizarConfiguracionBaseProgramaCommand(Direccion, creado.Id, "Beca Excelencia UCAB", 1800m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.COMPLETO, true),
            CancellationToken.None);
        Assert.Equal(1800m, act.MontoPorPeriodo);

        // Configurar condiciones de permanencia publica CondicionesPermanenciaConfiguradas.v1
        var configCond = new ConfigurarCondicionesProgramaHandler(progRepo, consultorDon, univRepo, outbox, uow, reloj);
        await configCond.Handle(
            new ConfigurarCondicionesProgramaCommand(Direccion, creado.Id, "15,5", true, 30, new[] { "NOTAS" }, 12, "Renovar cada periodo"),
            CancellationToken.None);
        Assert.Contains(outbox.Eventos, e => e.EventType == ConfigurarCondicionesProgramaHandler.NombreEventoIntegracion);

        // Configurar compromiso publica CompromisoRequerido.v1
        var configComp = new ConfigurarCompromisoProgramaHandler(progRepo, consultorDon, univRepo, outbox, uow, reloj);
        await configComp.Handle(
            new ConfigurarCompromisoProgramaCommand(Direccion, creado.Id, true, "Servicio comunitario de 30h"),
            CancellationToken.None);
        Assert.Contains(outbox.Eventos, e => e.EventType == ConfigurarCompromisoProgramaHandler.NombreEventoIntegracion);

        // Configurar y consultar política de consecuencias (RF-25)
        var configPol = new ConfigurarPoliticaConsecuenciasHandler(progRepo, outbox, uow, reloj);
        var pol = await configPol.Handle(
            new ConfigurarPoliticaConsecuenciasCommand(Direccion, creado.Id, new[] { "LLAMADO_ATENCION", "SUSPENSION" }, "Escala según gravedad"),
            CancellationToken.None);
        Assert.True(pol.TieneCondicionesPermanencia);
        Assert.Equal(2, pol.Contempladas.Count);
        Assert.Contains(outbox.Eventos, e => e.EventType == ConfigurarPoliticaConsecuenciasHandler.NombreEventoIntegracion);

        var exConsecuencia = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            configPol.Handle(new ConfigurarPoliticaConsecuenciasCommand(Direccion, creado.Id, new[] { "INEXISTENTE" }, "Desc"), CancellationToken.None));
        Assert.Equal("CONSECUENCIA_DESCONOCIDA", exConsecuencia.Codigo);

        var consultarPol = new ConsultarPoliticaConsecuenciasHandler(progRepo);
        var polConsultada = await consultarPol.Handle(new ConsultarPoliticaConsecuenciasQuery(Direccion, creado.Id), CancellationToken.None);
        Assert.Equal(pol.Contempladas, polConsultada.Contempladas);
    }

    // ── Universidades (RF-14 + Outbox ConvenioUniversidadActualizado.v1) ──────

    [Fact]
    public async Task Universidades_RegistrarYActualizarConvenio_PublicaEventoSinDatosContactoNiTerminos()
    {
        var univRepo = new UniversidadRepoEnMemoria();
        var outbox = new OutboxCatalogoFalso();
        var uow = new UnidadTrabajoCatalogoFalsa();
        var reloj = new RelojPruebaS2(BaseUtc);

        var registrar = new RegistrarUniversidadAliadaHandler(univRepo, uow, outbox, reloj);
        var creada = await registrar.Handle(
            new RegistrarUniversidadAliadaCommand(
                Direccion,
                "UCAB",
                "Cláusula confidencial",
                ViaDatosAcademicos.MANUAL,
                new ContactoDesignadoDto("Juan Enlace", "enlace@ucab.edu.ve", "+584121234567")),
            CancellationToken.None);

        var actualizar = new ActualizarConvenioUniversidadHandler(univRepo, uow, outbox, reloj);
        await actualizar.Handle(
            new ActualizarConvenioUniversidadCommand(
                Direccion,
                creada.Id,
                "UCAB Guayana",
                "Nuevos términos confidenciales",
                ViaDatosAcademicos.API,
                new ContactoDesignadoDto("María Enlace", "maria@ucab.edu.ve", "+584149998877")),
            CancellationToken.None);

        var eventos = outbox.Eventos
            .Where(e => e.EventType == "ConvenioUniversidadActualizado.v1")
            .Select(e => Assert.IsType<ConvenioUniversidadActualizadoV1>(e.Payload))
            .ToList();

        Assert.Equal(2, eventos.Count);
        Assert.Equal("MANUAL", eventos[0].ViaDatosAcademicos);
        Assert.Equal("API", eventos[1].ViaDatosAcademicos);
        Assert.Equal("UCAB Guayana", eventos[1].Nombre);
    }

    // ── Donantes y aportes (RF-13) ────────────────────────────────────────────

    [Fact]
    public async Task DonantesYAportes_RegistraPublicaOutboxYSincronizaPresupuesto()
    {
        var donRepo = new DonanteRepoEnMemoria();
        var progRepo = new ProgramaRepoEnMemoria();
        var calRepo = new CalendarioRepoEnMemoria();
        var outbox = new OutboxCatalogoFalso();
        var sinc = new SincronizadorPresupuestoFalso();
        var uow = new UnidadTrabajoCatalogoFalsa();
        var reloj = new RelojPruebaS2(BaseUtc);

        var cal = CalendarioAcademico.CrearInstitucional();
        cal.AbrirPeriodo("2026-2", BaseUtc);
        calRepo.Institucional = cal;

        var programa = Programa.Crear("Becas STEM", new CodigoPeriodo("2026-2"), 10, 4, 1000m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.PARCIAL, false, BaseUtc);
        progRepo.Items.Add(programa);

        var regDonante = new RegistrarDonanteHandler(donRepo, uow, reloj);
        var donante = await regDonante.Handle(
            new RegistrarDonanteCommand(Direccion, "Fundación Futuro", TipoDonante.ORGANIZACION, new ContactoDonanteDto("info@futuro.org", "+582120000000")),
            CancellationToken.None);

        var regAporte = new RegistrarAporteHandler(donRepo, progRepo, calRepo, outbox, uow, reloj, sinc);
        var exSinPermiso = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            regAporte.Handle(new RegistrarAporteCommand(Finanzas, donante.Id, programa.Id, 25000m, "USD", "2026-2"), CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_DONANTES", exSinPermiso.Codigo);

        var res = await regAporte.Handle(
            new RegistrarAporteCommand(Direccion, donante.Id, programa.Id, 25000m, "USD", "2026-2"),
            CancellationToken.None);

        Assert.Equal(25000m, res.Aporte.Monto);
        Assert.Single(outbox.Eventos, e => e.EventType == RegistrarAporteHandler.NombreEventoIntegracion);
        Assert.Single(sinc.AportesAplicados);

        var exMonto = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            regAporte.Handle(new RegistrarAporteCommand(Direccion, donante.Id, programa.Id, 0m, "USD", "2026-2"), CancellationToken.None));
        Assert.Equal("MONTO_APORTE_INVALIDO", exMonto.Codigo);
    }

    // ── Presupuesto, reservas y conciliador ADR-26 (RF-12) ────────────────────

    [Fact]
    public async Task Presupuesto_ReservarConfirmarLiberarRevocarYDesembolsar_GestionaSaldosYOutbox()
    {
        var progRepo = new ProgramaRepoEnMemoria();
        var presRepo = new PresupuestoRepoEnMemoria();
        var calRepo = new CalendarioRepoEnMemoria();
        var outbox = new OutboxCatalogoFalso();
        var uow = new UnidadTrabajoCatalogoFalsa();
        var ejecutor = new EjecutorConcurrenciaDirecto();
        var reloj = new RelojPruebaS2(BaseUtc);

        var programa = Programa.Crear("Becas Salud", new CodigoPeriodo("2026-2"), 5, 2, 1000m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.PARCIAL, false, BaseUtc);
        progRepo.Items.Add(programa);

        var presupuesto = PresupuestoPrograma.Crear(programa.Id, 5, "USD", BaseUtc);
        presupuesto.RegistrarAporte(new Dinero(20000m, "USD"), BaseUtc);
        presRepo.Items.Add(presupuesto);

        var reservarOferta = new ReservarOfertaInternaHandler(progRepo, presRepo, calRepo, ejecutor, uow, reloj);
        var cicloId = Guid.NewGuid();
        var r1 = await reservarOferta.Handle(
            new ReservarOfertaInternaCommand(programa.Id, Guid.NewGuid(), cicloId, Guid.NewGuid(), "2026-2"),
            CancellationToken.None);
        Assert.Equal(2000m, r1.MontoCalculado); // 1000 * 2 periodos (R32)

        var vincular = new VincularReservaHandler(presRepo, ejecutor, uow, reloj);
        await vincular.Handle(new VincularReservaCommand(r1.ReservaId, Guid.NewGuid()), CancellationToken.None);

        var confirmar = new ConfirmarReservaHandler(presRepo, ejecutor, uow, reloj);
        await confirmar.Handle(new ConfirmarReservaCommand(r1.ReservaId), CancellationToken.None);
        Assert.Equal(2000m, presupuesto.Otorgado);

        var desembolsar = new RegistrarDesembolsoPresupuestoHandler(presRepo, ejecutor, uow, reloj);
        await desembolsar.Handle(new RegistrarDesembolsoPresupuestoCommand(programa.Id, 1000m, "USD"), CancellationToken.None);
        Assert.Equal(1000m, presupuesto.Desembolsado);

        var revocar = new LiberarBecaRevocadaHandler(presRepo, outbox, ejecutor, uow, reloj);
        await revocar.Handle(new LiberarBecaRevocadaCommand(programa.Id, 1000m, "USD", null, Guid.NewGuid()), CancellationToken.None);
        Assert.Single(outbox.Eventos, e => e.EventType == LiberarReservaInternaHandler.NombreEventoCupoLiberado);

        // Segunda reserva que se libera por rechazo -> emite CupoLiberado.v1; segunda liberación es idempotente
        var r2 = await reservarOferta.Handle(
            new ReservarOfertaInternaCommand(programa.Id, Guid.NewGuid(), cicloId, Guid.NewGuid(), "2026-2"),
            CancellationToken.None);
        var liberar = new LiberarReservaInternaHandler(presRepo, outbox, ejecutor, uow, reloj);
        await liberar.Handle(new LiberarReservaInternaCommand(r2.ReservaId, Guid.NewGuid(), MotivoLiberacionReserva.RECHAZO), CancellationToken.None);
        var guardadosAntes = uow.Guardados;
        await liberar.Handle(new LiberarReservaInternaCommand(r2.ReservaId, Guid.NewGuid(), MotivoLiberacionReserva.RECHAZO), CancellationToken.None);
        Assert.Equal(guardadosAntes, uow.Guardados);
    }

    [Fact]
    public async Task ConciliadorReservasHuerfanas_VinculaLiberaYHaceFailClosedCuandoS4NoResponde()
    {
        var presRepo = new PresupuestoRepoEnMemoria();
        var consultorS4 = new ConsultorVinculoS4Falso();
        var sender = new SenderGrabadorS2();
        var reloj = new RelojPruebaS2(BaseUtc.AddHours(2));

        var presupuesto = PresupuestoPrograma.Crear(Guid.NewGuid(), 10, "USD", BaseUtc);
        presupuesto.RegistrarAporte(new Dinero(50000m, "USD"), BaseUtc);
        var rConVinculo = presupuesto.ReservarOferta(Guid.NewGuid(), Guid.NewGuid(), "2026-2", new Dinero(1000m, "USD"), 2, Guid.NewGuid(), BaseUtc);
        var rSinVinculo = presupuesto.ReservarOferta(Guid.NewGuid(), Guid.NewGuid(), "2026-2", new Dinero(1000m, "USD"), 2, Guid.NewGuid(), BaseUtc);
        var rS4Caido = presupuesto.ReservarOferta(Guid.NewGuid(), Guid.NewGuid(), "2026-2", new Dinero(1000m, "USD"), 2, Guid.NewGuid(), BaseUtc);
        presRepo.Items.Add(presupuesto);

        consultorS4.Respuestas[rConVinculo.Id] = new ResultadoConsultaVinculoS4(
            true, new EstadoVinculoReservaS4(rConVinculo.Id, true, "OFERTA", Guid.NewGuid(), reloj.AhoraUtc));
        consultorS4.Respuestas[rSinVinculo.Id] = new ResultadoConsultaVinculoS4(
            true, new EstadoVinculoReservaS4(rSinVinculo.Id, false, "NINGUNO", null, reloj.AhoraUtc));
        consultorS4.Respuestas[rS4Caido.Id] = new ResultadoConsultaVinculoS4(false, null, "Timeout S4");

        var handler = new ConciliarReservasHuerfanasHandler(presRepo, consultorS4, sender, reloj);
        var res = await handler.Handle(new ConciliarReservasHuerfanasCommand(), CancellationToken.None);

        Assert.Equal(3, res.Evaluadas);
        Assert.Equal(1, res.Vinculadas);
        Assert.Equal(1, res.Liberadas);
        Assert.Equal(1, res.OmitidasPorFalloS4);
        Assert.Single(sender.ComandosEnviados.OfType<VincularReservaCommand>());
        Assert.Single(sender.ComandosEnviados.OfType<LiberarReservaInternaCommand>());
    }
}
