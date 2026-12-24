using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class NotificacionesHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 8, 12, 0, 0, TimeSpan.Zero); // 08:00 UTC-4

    [Fact]
    public async Task HU29_1_Escenario8_FallaEnvio()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo)
        {
            SimularFallo = _ => "SMTP 550 rechazado por proveedor"
        };
        var mariaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        correlacion.Contactos[mariaId] = new ContactoUsuarioNotificacion(mariaId, "maria@ucab.edu.ve", null, "POSTULANTE", "María");

        var handler = CrearDespachadorHito(repo, correlacion, [canalCorreo]);
        var plantilla = GeneradorPlantillaNotificacion.GenerarPostulacionRecibida("María", "Becas Ingeniería 2026-2");

        var res = await handler.Handle(
            new DespacharNotificacionHitoCommand(programaId, mariaId, "POSTULACION_RECIBIDA", postulacionId, plantilla),
            CancellationToken.None);

        Assert.Equal(1, res.Creados);
        Assert.Equal(0, res.Entregados);
        Assert.Equal(1, res.Fallidos);

        var registro = Assert.Single(repo.Envios);
        Assert.Equal(EstadoEnvio.FALLIDO, registro.Estado);
        Assert.Null(registro.EntregadoEnUtc);
        Assert.Contains("SMTP 550", registro.DetalleError);
    }

    [Fact]
    public async Task HU29_1_Escenario9_IdempotenciaReproceso()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);
        var mariaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        correlacion.Contactos[mariaId] = new ContactoUsuarioNotificacion(mariaId, "maria@ucab.edu.ve", null, "POSTULANTE", "María");

        var handler = CrearDespachadorHito(repo, correlacion, [canalCorreo]);
        var plantilla = GeneradorPlantillaNotificacion.GenerarPostulacionRecibida("María", "Becas Ingeniería 2026-2");
        var cmd = new DespacharNotificacionHitoCommand(programaId, mariaId, "POSTULACION_RECIBIDA", postulacionId, plantilla);

        var primero = await handler.Handle(cmd, CancellationToken.None);
        var segundo = await handler.Handle(cmd, CancellationToken.None);

        Assert.Equal(1, primero.Entregados);
        Assert.Equal(0, segundo.Creados);
        Assert.Equal(1, segundo.OmitidosPorIdempotencia);
        Assert.Single(canalCorreo.MensajesEnviados);
    }

    [Fact]
    public async Task HU29_1_Escenario12_DosBecasCanalesPorPrograma()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);
        var canalSms = new CanalNotificacionFalso(CanalNotificacionTipo.Sms);

        var progIngenieria = Guid.NewGuid();
        var progSalud = Guid.NewGuid();
        var luciaId = Guid.NewGuid();
        var becaSaludId = Guid.NewGuid();

        var configIng = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIngenieria, Ahora);
        configIng.ActualizarCanales(true, [CanalNotificacionTipo.Sms], Ahora);
        repo.Configuraciones[progIngenieria] = configIng;

        var configSalud = ConfiguracionNotificacionPrograma.CrearPorDefecto(progSalud, Ahora);
        repo.Configuraciones[progSalud] = configSalud;

        correlacion.Contactos[luciaId] = new ContactoUsuarioNotificacion(luciaId, "lucia@ucab.edu.ve", "+584141112233", "BECARIO", "Lucía");

        var handler = CrearDespachadorHito(repo, correlacion, [canalCorreo, canalSms]);
        var plantilla = GeneradorPlantillaNotificacion.GenerarBecaActivada("Lucía", "Becas Salud");

        var res = await handler.Handle(
            new DespacharNotificacionHitoCommand(progSalud, luciaId, "BECA_ACTIVADA", becaSaludId, plantilla),
            CancellationToken.None);

        Assert.Equal(1, res.Entregados);
        Assert.Single(canalCorreo.MensajesEnviados);
        Assert.Empty(canalSms.MensajesEnviados);
    }

    [Fact]
    public async Task HU29_1_Escenario13_AvisoUsuarioInterno()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);

        var progIngenieria = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var becaPedroId = Guid.NewGuid();
        correlacion.Contactos[coordinadorId] = new ContactoUsuarioNotificacion(coordinadorId, "coord.ing@ascenso.org", null, "COORDINADOR", "Coord Ingeniería");

        var handler = CrearDespachadorHito(repo, correlacion, [canalCorreo]);
        var plantilla = GeneradorPlantillaNotificacion.GenerarAvisoRevisionSuspensionCoordinador(
            becaPedroId,
            "Becas Ingeniería",
            new DateOnly(2026, 11, 15));
        var cmd = new DespacharNotificacionHitoCommand(
            progIngenieria,
            coordinadorId,
            "REVISION_SUSPENSION_ALCANZADA",
            becaPedroId,
            plantilla);

        var primero = await handler.Handle(cmd, CancellationToken.None);
        var segundo = await handler.Handle(cmd, CancellationToken.None);

        Assert.Equal(1, primero.Entregados);
        Assert.Equal(0, segundo.Creados);
        Assert.Equal(1, segundo.OmitidosPorIdempotencia);
        var registro = Assert.Single(repo.Envios);
        Assert.Equal(coordinadorId, registro.DestinatarioId);
        Assert.Equal(EstadoEnvio.ENTREGADO, registro.Estado);
    }

    [Fact]
    public async Task HU29_2_Escenario1_EnvioCicloMasivo()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIng = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng]);

        var destinatarios = Enumerable.Range(1, 50)
            .Select(i =>
            {
                var uid = Guid.NewGuid();
                correlacion.Contactos[uid] = new ContactoUsuarioNotificacion(uid, $"postulante{i}@ucab.edu.ve", null, "POSTULANTE", $"Postulante {i}");
                return new DestinatarioEnvioMasivoDto(uid, Guid.NewGuid(), $"Postulante {i}", i % 2 == 0 ? "Preseleccionado" : "No seleccionado");
            })
            .ToArray();

        var iniciarHandler = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        var res = await iniciarHandler.Handle(
            new IniciarEnvioMasivoCicloCommand(coord, progIng, cicloId, "Becas Ingeniería 2026-2", "RESULTADO_EVALUACION_CICLO", destinatarios),
            CancellationToken.None);

        Assert.NotNull(res.LoteId);
        Assert.Equal(50, res.TotalDestinatarios);
        Assert.Equal(50, res.EnviosEncolados);
        Assert.Equal(50, cola.Encolados.Count);

        var ejecutarHandler = new EjecutarEnvioPendienteHandler(repo, [canalCorreo], uow, reloj);
        foreach (var envioId in cola.Encolados)
        {
            var estado = await ejecutarHandler.Handle(new EjecutarEnvioPendienteCommand(envioId), CancellationToken.None);
            Assert.Equal(EstadoEnvio.ENTREGADO, estado);
        }

        Assert.Equal(50, canalCorreo.MensajesEnviados.Count);
        Assert.All(repo.Envios, e => Assert.Equal(EstadoEnvio.ENTREGADO, e.Estado));
    }

    [Fact]
    public async Task HU29_2_Escenario2_CoordinadorNoEspera()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIng = Guid.NewGuid();
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng]);
        var destinatarios = Enumerable.Range(1, 20)
            .Select(i => new DestinatarioEnvioMasivoDto(Guid.NewGuid(), Guid.NewGuid(), $"Post {i}", "Evaluado"))
            .ToArray();

        var iniciarHandler = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        var res = await iniciarHandler.Handle(
            new IniciarEnvioMasivoCicloCommand(coord, progIng, Guid.NewGuid(), "Becas Ingeniería 2026-2", "RESULTADO_EVALUACION_CICLO", destinatarios),
            CancellationToken.None);

        // El comando responde inmediatamente tras encolar sin esperar a que el worker despache los envíos
        Assert.Equal(20, res.EnviosEncolados);
        Assert.All(repo.Envios, e => Assert.Equal(EstadoEnvio.PENDIENTE, e.Estado));

        // El coordinador puede ejecutar otra operación (consultar configuración) de inmediato
        var consultaConfig = new ObtenerConfiguracionNotificacionesHandler(repo);
        var configDto = await consultaConfig.Handle(new ObtenerConfiguracionNotificacionesQuery(coord, progIng), CancellationToken.None);
        Assert.True(configDto.CorreoActivo);
    }

    [Fact]
    public async Task HU29_2_Escenario3_OtrosUsuariosNoBloqueados()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIng = Guid.NewGuid();
        var progSalud = Guid.NewGuid();
        var coordIng = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng]);

        var masivo = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        await masivo.Handle(
            new IniciarEnvioMasivoCicloCommand(
                coordIng,
                progIng,
                Guid.NewGuid(),
                "Becas Ingeniería 2026-2",
                "RESULTADO_EVALUACION_CICLO",
                [new DestinatarioEnvioMasivoDto(Guid.NewGuid(), Guid.NewGuid(), "Post 1", "Preseleccionado")]),
            CancellationToken.None);

        // Mientras el envío masivo de Ingeniería sigue pendiente en cola, otro programa despacha su hito sin bloqueo
        var postulanteSalud = Guid.NewGuid();
        correlacion.Contactos[postulanteSalud] = new ContactoUsuarioNotificacion(postulanteSalud, "salud@ucab.edu.ve", null, "POSTULANTE", "Ana");
        var despachador = new DespacharNotificacionHitoHandler(repo, correlacion, [canalCorreo], cola, uow, reloj);
        var resSalud = await despachador.Handle(
            new DespacharNotificacionHitoCommand(
                progSalud,
                postulanteSalud,
                "POSTULACION_RECIBIDA",
                Guid.NewGuid(),
                GeneradorPlantillaNotificacion.GenerarPostulacionRecibida("Ana", "Becas Salud")),
            CancellationToken.None);

        Assert.Equal(1, resSalud.Entregados);
        Assert.Equal(1, repo.Envios.Count(e => e.ProgramaId == progIng && e.Estado == EstadoEnvio.PENDIENTE));
    }

    [Fact]
    public async Task HU29_2_Escenario4_FallaParcialReintentoSelectivo()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIng = Guid.NewGuid();
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng]);
        var destinatarios = Enumerable.Range(1, 10)
            .Select(i =>
            {
                var uid = Guid.NewGuid();
                correlacion.Contactos[uid] = new ContactoUsuarioNotificacion(uid, $"user{i}@ucab.edu.ve", null, "POSTULANTE", $"User {i}");
                return new DestinatarioEnvioMasivoDto(uid, Guid.NewGuid(), $"User {i}", "Preseleccionado");
            })
            .ToArray();

        var iniciar = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        var res = await iniciar.Handle(
            new IniciarEnvioMasivoCicloCommand(coord, progIng, Guid.NewGuid(), "Becas Ingeniería 2026-2", "RESULTADO_EVALUACION_CICLO", destinatarios),
            CancellationToken.None);

        var fallanInicialmente = new HashSet<string> { "user2@ucab.edu.ve", "user5@ucab.edu.ve" };
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo)
        {
            SimularFallo = m => fallanInicialmente.Contains(m.DestinatarioDireccion) ? "Timeout SMTP" : null
        };

        var ejecutar = new EjecutarEnvioPendienteHandler(repo, [canalCorreo], uow, reloj);
        foreach (var id in cola.Encolados.ToArray())
        {
            await ejecutar.Handle(new EjecutarEnvioPendienteCommand(id), CancellationToken.None);
        }

        Assert.Equal(8, repo.Envios.Count(e => e.Estado == EstadoEnvio.ENTREGADO));
        Assert.Equal(2, repo.Envios.Count(e => e.Estado == EstadoEnvio.FALLIDO));

        // Se reintentan únicamente los 2 fallidos
        cola.Encolados.Clear();
        canalCorreo.SimularFallo = null;
        canalCorreo.MensajesEnviados.Clear();

        var reintentar = new ReintentarEnviosFallidosLoteHandler(repo, cola, uow, reloj);
        var resReintento = await reintentar.Handle(
            new ReintentarEnviosFallidosLoteCommand(coord, progIng, res.LoteId!.Value),
            CancellationToken.None);

        Assert.Equal(2, resReintento.EnviosReencolados);
        Assert.Equal(2, cola.Encolados.Count);

        foreach (var id in cola.Encolados)
        {
            await ejecutar.Handle(new EjecutarEnvioPendienteCommand(id), CancellationToken.None);
        }

        Assert.Equal(2, canalCorreo.MensajesEnviados.Count);
        Assert.All(repo.Envios, e => Assert.Equal(EstadoEnvio.ENTREGADO, e.Estado));
    }

    [Fact]
    public async Task HU29_2_Escenario5_DisparoDuplicadoMasivo()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIng = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng]);
        var destinatarios = new[]
        {
            new DestinatarioEnvioMasivoDto(Guid.NewGuid(), Guid.NewGuid(), "Ana", "Preseleccionado"),
            new DestinatarioEnvioMasivoDto(Guid.NewGuid(), Guid.NewGuid(), "Luis", "No seleccionado")
        };

        var iniciar = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        var cmd = new IniciarEnvioMasivoCicloCommand(coord, progIng, cicloId, "Becas Ingeniería 2026-2", "RESULTADO_EVALUACION_CICLO", destinatarios);

        var primero = await iniciar.Handle(cmd, CancellationToken.None);
        var segundo = await iniciar.Handle(cmd, CancellationToken.None);

        Assert.Equal(2, primero.EnviosEncolados);
        Assert.Equal(0, segundo.EnviosEncolados);
        Assert.Equal(2, segundo.OmitidosPorIdempotencia);
        Assert.Equal(2, repo.Envios.Count);
    }

    [Fact]
    public async Task HU29_2_Escenario6_CicloSinDestinatarios()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progSalud = Guid.NewGuid();
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progSalud]);

        var iniciar = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        var res = await iniciar.Handle(
            new IniciarEnvioMasivoCicloCommand(coord, progSalud, Guid.NewGuid(), "Becas Salud 2026-2", "RESULTADO_EVALUACION_CICLO"),
            CancellationToken.None);

        Assert.Null(res.LoteId);
        Assert.Equal(0, res.TotalDestinatarios);
        Assert.Equal(0, res.EnviosEncolados);
        Assert.Empty(repo.Envios);
        Assert.Empty(cola.Encolados);
    }

    [Fact]
    public async Task HU29_2_Escenario7_InterrupcionYReanudacion()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var cola = new ColaDespachoFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIng = Guid.NewGuid();
        var coord = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progIng]);
        var destinatarios = Enumerable.Range(1, 10)
            .Select(i =>
            {
                var uid = Guid.NewGuid();
                correlacion.Contactos[uid] = new ContactoUsuarioNotificacion(uid, $"p{i}@ucab.edu.ve", null, "POSTULANTE", $"P{i}");
                return new DestinatarioEnvioMasivoDto(uid, Guid.NewGuid(), $"P{i}", "Preseleccionado");
            })
            .ToArray();

        var iniciar = new IniciarEnvioMasivoCicloHandler(repo, correlacion, cola, uow, reloj);
        await iniciar.Handle(
            new IniciarEnvioMasivoCicloCommand(coord, progIng, Guid.NewGuid(), "Becas Ingeniería 2026-2", "RESULTADO_EVALUACION_CICLO", destinatarios),
            CancellationToken.None);

        var ejecutar = new EjecutarEnvioPendienteHandler(repo, [canalCorreo], uow, reloj);

        // Se procesan solo 4 y ocurre una interrupción
        foreach (var id in cola.Encolados.Take(4))
        {
            await ejecutar.Handle(new EjecutarEnvioPendienteCommand(id), CancellationToken.None);
        }

        Assert.Equal(4, canalCorreo.MensajesEnviados.Count);

        // Al reanudar, el worker lee los pendientes restantes desde persistencia
        var pendientes = await repo.ListarEnviosPendientesAsync(100, CancellationToken.None);
        Assert.Equal(6, pendientes.Count);

        foreach (var pendiente in pendientes)
        {
            await ejecutar.Handle(new EjecutarEnvioPendienteCommand(pendiente.Id), CancellationToken.None);
        }

        // Ninguno de los 4 iniciales se reenvió; total exacto 10
        Assert.Equal(10, canalCorreo.MensajesEnviados.Count);
        Assert.Equal(10, canalCorreo.MensajesEnviados.Select(m => m.DestinatarioDireccion).Distinct().Count());
    }

    [Fact]
    public async Task HU30_1_Escenario4_RecordatorioReportePendiente()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var vencimientos = new ConsultaVencimientosFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);

        var progIng = Guid.NewGuid();
        var pedroId = Guid.NewGuid();
        var luciaId = Guid.NewGuid();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIng, Ahora);
        config.ActualizarDiasAnticipacion([7, 2], Ahora);
        repo.Configuraciones[progIng] = config;

        correlacion.Contactos[pedroId] = new ContactoUsuarioNotificacion(pedroId, "pedro@ucab.edu.ve", null, "BECARIO", "Pedro");
        correlacion.Contactos[luciaId] = new ContactoUsuarioNotificacion(luciaId, "lucia@ucab.edu.ve", null, "BECARIO", "Lucía");

        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.REPORTE_ACADEMICO, Guid.NewGuid(), pedroId, progIng,
            "Reporte académico 2026-2", new DateOnly(2027, 2, 20), "Activa", Cumplido: false));
        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.REPORTE_ACADEMICO, Guid.NewGuid(), luciaId, progIng,
            "Reporte académico 2026-2", new DateOnly(2027, 2, 20), "Activa", Cumplido: true));

        var hoy13FebUtc4 = new DateTimeOffset(2027, 2, 13, 8, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();
        var handler = CrearProcesadorRecordatorios(repo, correlacion, vencimientos, [canalCorreo], hoy13FebUtc4);

        var res = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);

        Assert.Equal(1, res.Entregados);
        var msg = Assert.Single(canalCorreo.MensajesEnviados);
        Assert.Equal("pedro@ucab.edu.ve", msg.DestinatarioDireccion);
        Assert.Contains("Reporte académico 2026-2", msg.Cuerpo);
        Assert.Contains("hasta las 23:59 (UTC-4) del 20/02/2027", msg.Cuerpo);
        Assert.Contains("Entregar tu reporte académico", msg.Cuerpo);
    }

    [Fact]
    public async Task HU30_1_Escenario5_RecordatorioRenovacion()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var vencimientos = new ConsultaVencimientosFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);

        var progIng = Guid.NewGuid();
        var luciaId = Guid.NewGuid();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIng, Ahora);
        config.ActualizarDiasAnticipacion([2], Ahora);
        repo.Configuraciones[progIng] = config;
        correlacion.Contactos[luciaId] = new ContactoUsuarioNotificacion(luciaId, "lucia@ucab.edu.ve", null, "BECARIO", "Lucía");

        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.VENTANA_RENOVACION, Guid.NewGuid(), luciaId, progIng,
            "Ventana de renovación 2026-2", new DateOnly(2026, 12, 15), "Activa", Cumplido: false));

        var hoy13DicUtc4 = new DateTimeOffset(2026, 12, 13, 8, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();
        var handler = CrearProcesadorRecordatorios(repo, correlacion, vencimientos, [canalCorreo], hoy13DicUtc4);

        var res = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);

        Assert.Equal(1, res.Entregados);
        var msg = Assert.Single(canalCorreo.MensajesEnviados);
        Assert.Contains("Solicitar tu renovación", msg.Cuerpo);
        Assert.Contains("hasta las 23:59 (UTC-4) del 15/12/2026", msg.Cuerpo);
    }

    [Fact]
    public async Task HU30_1_Escenario6_RecordatorioDocumentoRechazado()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var vencimientos = new ConsultaVencimientosFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);

        var progIng = Guid.NewGuid();
        var mariaId = Guid.NewGuid();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIng, Ahora);
        config.ActualizarDiasAnticipacion([7, 2], Ahora);
        repo.Configuraciones[progIng] = config;
        correlacion.Contactos[mariaId] = new ContactoUsuarioNotificacion(mariaId, "maria@ucab.edu.ve", null, "POSTULANTE", "María");

        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.DOCUMENTO_RECHAZADO, Guid.NewGuid(), mariaId, progIng,
            "Constancia de ingresos rechazada", new DateOnly(2026, 11, 15), "Observada", Cumplido: false));

        var hoy08NovUtc4 = new DateTimeOffset(2026, 11, 8, 8, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();
        var handler = CrearProcesadorRecordatorios(repo, correlacion, vencimientos, [canalCorreo], hoy08NovUtc4);

        var res = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);

        Assert.Equal(1, res.Entregados);
        var msg = Assert.Single(canalCorreo.MensajesEnviados);
        Assert.Contains("Volver a subir el documento rechazado", msg.Cuerpo);
        Assert.Contains("hasta las 23:59 (UTC-4) del 15/11/2026", msg.Cuerpo);
    }

    [Fact]
    public async Task HU30_1_Escenario10_CoordinadorOtroProgramaRecordatorios()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var uow = new UnidadTrabajoFalsa();
        var reloj = new RelojFijoS6(Ahora);

        var progIngenieria = Guid.NewGuid();
        var progSalud = Guid.NewGuid();
        var carla = new ActorSolicitudComunicaciones(Guid.NewGuid(), "COORDINADOR", [progSalud]);

        var handler = new ActualizarRecordatoriosProgramaHandler(repo, correlacion, uow, reloj);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(new ActualizarRecordatoriosProgramaCommand(carla, progIngenieria, [7, 2]), CancellationToken.None));

        Assert.Equal(PoliticaAccesoNotificaciones.CodigoAccesoDenegado, ex.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", ex.Message);
        Assert.Equal(0, uow.Guardados);
    }

    [Fact]
    public async Task HU30_1_Escenario11_IdempotenciaRecordatorio()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var vencimientos = new ConsultaVencimientosFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);

        var progIng = Guid.NewGuid();
        var pedroId = Guid.NewGuid();
        var plazoId = Guid.NewGuid();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIng, Ahora);
        config.ActualizarDiasAnticipacion([7, 2], Ahora);
        repo.Configuraciones[progIng] = config;
        correlacion.Contactos[pedroId] = new ContactoUsuarioNotificacion(pedroId, "pedro@ucab.edu.ve", null, "BECARIO", "Pedro");

        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.REPORTE_ACADEMICO, plazoId, pedroId, progIng,
            "Reporte académico 2026-2", new DateOnly(2027, 2, 20), "Activa", Cumplido: false));

        var hoy13FebUtc4 = new DateTimeOffset(2027, 2, 13, 8, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();
        var handler = CrearProcesadorRecordatorios(repo, correlacion, vencimientos, [canalCorreo], hoy13FebUtc4);

        var primero = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);
        var segundo = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);

        Assert.Equal(1, primero.Entregados);
        Assert.Equal(0, segundo.EnviosCreados);
        Assert.Equal(1, segundo.OmitidosPorIdempotencia);
        Assert.Single(canalCorreo.MensajesEnviados);
    }

    [Fact]
    public async Task HU30_1_Escenario12_FallaEnvioRecordatorio()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var vencimientos = new ConsultaVencimientosFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo)
        {
            SimularFallo = _ => "Proveedor SMTP no disponible"
        };

        var progIng = Guid.NewGuid();
        var mariaId = Guid.NewGuid();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIng, Ahora);
        config.ActualizarDiasAnticipacion([7, 2], Ahora);
        repo.Configuraciones[progIng] = config;
        correlacion.Contactos[mariaId] = new ContactoUsuarioNotificacion(mariaId, "maria@ucab.edu.ve", null, "POSTULANTE", "María");

        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.DOCUMENTO_RECHAZADO, Guid.NewGuid(), mariaId, progIng,
            "Constancia de ingresos", new DateOnly(2026, 11, 15), "Observada", Cumplido: false));

        var hoy08NovUtc4 = new DateTimeOffset(2026, 11, 8, 8, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();
        var handler = CrearProcesadorRecordatorios(repo, correlacion, vencimientos, [canalCorreo], hoy08NovUtc4);

        var res = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);

        Assert.Equal(0, res.Entregados);
        Assert.Equal(1, res.Fallidos);
        var registro = Assert.Single(repo.Envios);
        Assert.Equal(EstadoEnvio.FALLIDO, registro.Estado);
        Assert.Contains("15/11/2026", registro.Cuerpo);
        // El vencimiento sigue activo en la proyección sin alterarse
        Assert.False(vencimientos.Items[0].Cumplido);
    }

    [Fact]
    public async Task HU30_1_Escenario13_ReportePorApiNoGeneraRecordatorio()
    {
        var repo = new RepositorioNotificacionesFalso();
        var correlacion = new RepositorioCorrelacionFalso();
        var vencimientos = new ConsultaVencimientosFalsa();
        var canalCorreo = new CanalNotificacionFalso(CanalNotificacionTipo.Correo);

        var progIng = Guid.NewGuid();
        var luciaId = Guid.NewGuid();
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(progIng, Ahora);
        config.ActualizarDiasAnticipacion([7, 2], Ahora);
        repo.Configuraciones[progIng] = config;
        correlacion.Contactos[luciaId] = new ContactoUsuarioNotificacion(luciaId, "lucia@ucab.edu.ve", null, "BECARIO", "Lucía");

        // Reporte ya recibido vía API_UNIVERSIDAD el 05/02/2027 -> Cumplido == true
        vencimientos.Items.Add(new VencimientoRecordatorioDto(
            TipoPlazoRecordatorio.REPORTE_ACADEMICO, Guid.NewGuid(), luciaId, progIng,
            "Reporte académico 2026-2", new DateOnly(2027, 2, 20), "Activa", Cumplido: true));

        var hoy13FebUtc4 = new DateTimeOffset(2027, 2, 13, 8, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();
        var handler = CrearProcesadorRecordatorios(repo, correlacion, vencimientos, [canalCorreo], hoy13FebUtc4);

        var res = await handler.Handle(new ProcesarRecordatoriosDiariosCommand(), CancellationToken.None);

        Assert.Equal(0, res.EnviosCreados);
        Assert.Empty(canalCorreo.MensajesEnviados);
    }

    // ── Helpers y dobles en memoria ──────────────────────────────────────────

    private static DespacharNotificacionHitoHandler CrearDespachadorHito(
        RepositorioNotificacionesFalso repo,
        RepositorioCorrelacionFalso correlacion,
        IEnumerable<ICanalNotificacion> canales) =>
        new(repo, correlacion, canales, new ColaDespachoFalsa(), new UnidadTrabajoFalsa(), new RelojFijoS6(Ahora));

    private static ProcesarRecordatoriosDiariosHandler CrearProcesadorRecordatorios(
        RepositorioNotificacionesFalso repo,
        RepositorioCorrelacionFalso correlacion,
        ConsultaVencimientosFalsa vencimientos,
        IEnumerable<ICanalNotificacion> canales,
        DateTimeOffset ahoraUtc) =>
        new(repo, correlacion, vencimientos, canales, new ColaDespachoFalsa(), new UnidadTrabajoFalsa(), new RelojFijoS6(ahoraUtc));

    private sealed class RelojFijoS6(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class UnidadTrabajoFalsa : IUnidadTrabajoComunicaciones
    {
        public int Guardados { get; private set; }

        public Task<int> GuardarCambiosAsync(CancellationToken ct = default)
        {
            Guardados++;
            return Task.FromResult(1);
        }
    }

    private sealed class ColaDespachoFalsa : IColaDespachoNotificaciones
    {
        public List<Guid> Encolados { get; } = [];

        public ValueTask EncolarEnvioAsync(Guid registroEnvioId, CancellationToken ct = default)
        {
            Encolados.Add(registroEnvioId);
            return ValueTask.CompletedTask;
        }

        public ValueTask EncolarEnviosAsync(IReadOnlyCollection<Guid> registroEnvioIds, CancellationToken ct = default)
        {
            Encolados.AddRange(registroEnvioIds);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class CanalNotificacionFalso(CanalNotificacionTipo canal) : ICanalNotificacion
    {
        public CanalNotificacionTipo Canal { get; } = canal;
        public Func<MensajeNotificacion, string?>? SimularFallo { get; set; }
        public List<MensajeNotificacion> MensajesEnviados { get; } = [];

        public Task<ResultadoEnvioCanal> EnviarAsync(MensajeNotificacion mensaje, CancellationToken ct = default)
        {
            var error = SimularFallo?.Invoke(mensaje);
            if (error is not null)
            {
                return Task.FromResult(new ResultadoEnvioCanal(false, error));
            }

            MensajesEnviados.Add(mensaje);
            return Task.FromResult(new ResultadoEnvioCanal(true));
        }
    }

    private sealed class ConsultaVencimientosFalsa : IConsultaVencimientosRecordatorios
    {
        public List<VencimientoRecordatorioDto> Items { get; } = [];

        public Task<IReadOnlyList<VencimientoRecordatorioDto>> ListarVencimientosActivosAsync(
            DateOnly fechaHoyUtc4,
            int maxAnticipacionDias,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<VencimientoRecordatorioDto>>(Items.ToArray());
    }

    private sealed class RepositorioCorrelacionFalso : IRepositorioCorrelacionNotificaciones
    {
        public Dictionary<Guid, ContactoUsuarioNotificacion> Contactos { get; } = [];
        public Dictionary<(string Tipo, Guid Id), CorrelacionReferenciaNotificacion> Referencias { get; } = [];
        public Dictionary<Guid, HashSet<Guid>> CoordinadoresPorPrograma { get; } = [];

        public Task<ContactoUsuarioNotificacion?> ObtenerContactoUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
            Task.FromResult(Contactos.TryGetValue(usuarioId, out var c) ? c : null);

        public Task<IReadOnlyDictionary<Guid, ContactoUsuarioNotificacion>> ObtenerContactosUsuariosAsync(
            IReadOnlyCollection<Guid> usuarioIds,
            CancellationToken ct = default)
        {
            IReadOnlyDictionary<Guid, ContactoUsuarioNotificacion> res = usuarioIds
                .Where(Contactos.ContainsKey)
                .Distinct()
                .ToDictionary(id => id, id => Contactos[id]);
            return Task.FromResult(res);
        }

        public Task UpsertContactoUsuarioAsync(ContactoUsuarioNotificacion contacto, DateTimeOffset ahoraUtc, CancellationToken ct = default)
        {
            Contactos[contacto.UsuarioId] = contacto;
            return Task.CompletedTask;
        }

        public Task<CorrelacionReferenciaNotificacion?> ObtenerReferenciaAsync(string tipoReferencia, Guid referenciaId, CancellationToken ct = default) =>
            Task.FromResult(Referencias.TryGetValue((tipoReferencia, referenciaId), out var r) ? r : null);

        public Task UpsertReferenciaAsync(CorrelacionReferenciaNotificacion referencia, DateTimeOffset ahoraUtc, CancellationToken ct = default)
        {
            Referencias[(referencia.TipoReferencia, referencia.ReferenciaId)] = referencia;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Guid>> ListarCoordinadoresDeProgramaAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                CoordinadoresPorPrograma.TryGetValue(programaId, out var set) ? set.ToArray() : []);

        public Task RegistrarCoordinadorDeProgramaAsync(Guid programaId, Guid coordinadorUsuarioId, DateTimeOffset ahoraUtc, CancellationToken ct = default)
        {
            if (!CoordinadoresPorPrograma.TryGetValue(programaId, out var set))
            {
                set = [];
                CoordinadoresPorPrograma[programaId] = set;
            }
            set.Add(coordinadorUsuarioId);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CorrelacionReferenciaNotificacion>> ListarPostulacionesPorCicloAsync(Guid cicloId, Guid programaId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CorrelacionReferenciaNotificacion>>(
                Referencias.Values.Where(r => r.TipoReferencia == "POSTULACION" && r.CicloId == cicloId && r.ProgramaId == programaId).ToArray());
    }

    private sealed class RepositorioNotificacionesFalso : IRepositorioNotificaciones
    {
        public Dictionary<Guid, ConfiguracionNotificacionPrograma> Configuraciones { get; } = [];
        public List<RegistroEnvio> Envios { get; } = [];

        public Task<ConfiguracionNotificacionPrograma?> ObtenerConfiguracionPorProgramaAsync(Guid programaId, CancellationToken ct = default) =>
            Task.FromResult(Configuraciones.TryGetValue(programaId, out var c) ? c : null);

        public Task<IReadOnlyList<ConfiguracionNotificacionPrograma>> ListarConfiguracionesConRecordatoriosAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ConfiguracionNotificacionPrograma>>(
                Configuraciones.Values.Where(c => c.DiasAnticipacionRecordatorio.Count > 0).ToArray());

        public Task AgregarConfiguracionAsync(ConfiguracionNotificacionPrograma configuracion, CancellationToken ct = default)
        {
            Configuraciones[configuracion.ProgramaId] = configuracion;
            return Task.CompletedTask;
        }

        public Task<RegistroEnvio?> ObtenerEnvioPorIdAsync(Guid envioId, CancellationToken ct = default) =>
            Task.FromResult(Envios.FirstOrDefault(e => e.Id == envioId));

        public Task<bool> ExisteEnvioPorClaveAsync(ClaveIdempotenciaEnvio clave, CancellationToken ct = default) =>
            Task.FromResult(Envios.Any(e => e.ClaveIdempotencia == clave));

        public Task<IReadOnlySet<ClaveIdempotenciaEnvio>> ObtenerClavesExistentesAsync(
            IReadOnlyCollection<ClaveIdempotenciaEnvio> claves,
            CancellationToken ct = default)
        {
            var buscadas = claves.ToHashSet();
            IReadOnlySet<ClaveIdempotenciaEnvio> encontradas = Envios
                .Select(e => e.ClaveIdempotencia)
                .Where(buscadas.Contains)
                .ToHashSet();
            return Task.FromResult(encontradas);
        }

        public Task AgregarEnvioAsync(RegistroEnvio envio, CancellationToken ct = default)
        {
            Envios.Add(envio);
            return Task.CompletedTask;
        }

        public Task AgregarEnviosAsync(IEnumerable<RegistroEnvio> envios, CancellationToken ct = default)
        {
            Envios.AddRange(envios);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RegistroEnvio>> ListarEnviosPendientesAsync(int tamanoLote, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<RegistroEnvio>>(
                Envios.Where(e => e.Estado == EstadoEnvio.PENDIENTE).Take(tamanoLote).ToArray());

        public Task<IReadOnlyList<RegistroEnvio>> ListarEnviosFallidosPorLoteAsync(Guid loteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<RegistroEnvio>>(
                Envios.Where(e => e.LoteId == loteId && e.Estado == EstadoEnvio.FALLIDO).ToArray());

        public Task<IReadOnlyList<RegistroEnvio>> ConsultarRegistrosEnvioAsync(
            Guid? programaId,
            Guid? loteId,
            EstadoEnvio? estado,
            string? hito,
            int pagina,
            int tamanoPagina,
            CancellationToken ct = default)
        {
            var q = Envios.AsEnumerable();
            if (programaId.HasValue) q = q.Where(e => e.ProgramaId == programaId.Value);
            if (loteId.HasValue) q = q.Where(e => e.LoteId == loteId.Value);
            if (estado.HasValue) q = q.Where(e => e.Estado == estado.Value);
            if (!string.IsNullOrWhiteSpace(hito)) q = q.Where(e => string.Equals(e.Hito, hito.Trim(), StringComparison.OrdinalIgnoreCase));
            return Task.FromResult<IReadOnlyList<RegistroEnvio>>(
                q.OrderByDescending(e => e.CreadoEnUtc).Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToArray());
        }
    }
}
