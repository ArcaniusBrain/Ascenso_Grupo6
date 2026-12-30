using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.TareasProgramadas;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Notificaciones;

public sealed partial class ConsumidorNotificacionesTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 8, 12, 0, 0, TimeSpan.Zero);

    private SqliteConnection _connection = null!;
    private ServiceProvider _sp = null!;

    public async Task InitializeAsync()
    {
        SQLitePCL.Batteries_V2.Init();
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Hangfire:Habilitado"] = "false",
                ["Notificaciones:Smtp:Host"] = "localhost",
                ["Notificaciones:Smtp:Puerto"] = "1025",
                ["Notificaciones:MaxReintentos"] = "1"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddComunicacionesReporteriaService(config, options => options.UseSqlite(_connection));

        // Reemplazamos canales por dobles en memoria para pruebas determinísticas
        var canalDescriptors = services.Where(d => d.ServiceType == typeof(ICanalNotificacion)).ToList();
        foreach (var d in canalDescriptors) services.Remove(d);

        var correoMemoria = new CanalMemoriaPrueba(CanalNotificacionTipo.Correo);
        var smsMemoria = new CanalMemoriaPrueba(CanalNotificacionTipo.Sms);
        services.AddSingleton(correoMemoria);
        services.AddSingleton<ICanalNotificacion>(correoMemoria);
        services.AddSingleton<ICanalNotificacion>(smsMemoria);

        // Reloj fijo controlable
        var relojDesc = services.FirstOrDefault(d => d.ServiceType == typeof(IRelojNegocio));
        if (relojDesc is not null) services.Remove(relojDesc);
        var reloj = new RelojPrueba(Ahora);
        services.AddSingleton(reloj);
        services.AddSingleton<IRelojNegocio>(reloj);

        _sp = services.BuildServiceProvider();

        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _sp.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ConsumidorNotificaciones_ProcesaLos16EventosV1_ConEnvelopeYJsonPlano_EIdempotenciaInbox()
    {
        var programaId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var ofertaRechazadaId = Guid.NewGuid();
        var ofertaExpiradaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();

        using var scope = _sp.CreateScope();
        var manejador = scope.ServiceProvider.GetRequiredService<ManejadorEventosNotificaciones>();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();

        // 1. UsuarioRegistradoV1 (JSON plano) — postulante y coordinador
        var evUsuarioId = Guid.NewGuid();
        var r1 = await manejador.ProcesarEventoAsync(
            evUsuarioId,
            ManejadorEventosNotificaciones.EventoUsuarioRegistrado,
            JsonSerializer.Serialize(new UsuarioRegistradoV1(postulanteId, "V-20111222", "maria@ucab.edu.ve", "+584141112233", "POSTULANTE"), Web));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, r1);

        // Reproceso con mismo EventId -> DUPLICADO_OMITIDO (Inbox)
        var r1Dup = await manejador.ProcesarEventoAsync(
            evUsuarioId,
            ManejadorEventosNotificaciones.EventoUsuarioRegistrado,
            JsonSerializer.Serialize(new UsuarioRegistradoV1(postulanteId, "V-20111222", "maria@ucab.edu.ve", "+584141112233", "POSTULANTE"), Web));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, r1Dup);

        await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoUsuarioRegistrado,
            JsonSerializer.Serialize(new UsuarioRegistradoV1(coordinadorId, "V-10111222", "coord@ascenso.org", "+584129998877", "COORDINADOR"), Web));

        // 2. DecisionRegistradaV1 (IntegrationEventEnvelope) -> correlaciona coordinador sin exponer Justificacion
        var decisionEnv = new IntegrationEventEnvelope<DecisionRegistradaV1>(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoDecisionRegistrada,
            1,
            programaId,
            Ahora,
            "S4",
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DecisionRegistradaV1(
                Guid.NewGuid(), "CONFIGURAR", "PROGRAMA", programaId.ToString(),
                programaId, null, coordinadorId, "COORDINADOR", false, Ahora,
                "JUSTIFICACION_INTERNA_SECRETA", null, null, "S4", null));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            decisionEnv.EventId, decisionEnv.EventType, JsonSerializer.Serialize(decisionEnv, Web)));

        // 3. PostulacionRecibidaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoPostulacionRecibida,
            JsonSerializer.Serialize(new PostulacionRecibidaV1(postulacionId, postulanteId, programaId, cicloId, "2026-2", Guid.NewGuid(), "Ingeniería", Ahora), Web)));

        // 4. OfertaEmitidaV1 (Envelope) -> enlace /ofertas/{ofertaId} y UTC-4 23:59
        var ofertaEnv = new IntegrationEventEnvelope<OfertaEmitidaV1>(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoOfertaEmitida,
            1,
            ofertaId,
            Ahora,
            "S4",
            Guid.NewGuid(),
            Guid.NewGuid(),
            new OfertaEmitidaV1(ofertaId, Guid.NewGuid(), postulacionId, postulanteId, programaId, cicloId, "2026-2", 2000m, 4, "USD", new DateOnly(2027, 1, 10)));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            ofertaEnv.EventId, ofertaEnv.EventType, JsonSerializer.Serialize(ofertaEnv, Web)));

        // 5. OfertaAceptadaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoOfertaAceptada,
            JsonSerializer.Serialize(new OfertaAceptadaV1(ofertaId, Guid.NewGuid(), postulacionId, postulanteId, programaId, cicloId, "2026-2", 2000m, "USD"), Web)));

        // 6. OfertaRechazadaV1 (resuelve postulante por PostulacionId)
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoOfertaRechazada,
            JsonSerializer.Serialize(new OfertaRechazadaV1(ofertaRechazadaId, Guid.NewGuid(), postulacionId, programaId, cicloId, 2000m, "USD"), Web)));

        // 7. OfertaExpiradaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoOfertaExpirada,
            JsonSerializer.Serialize(new OfertaExpiradaV1(ofertaExpiradaId, Guid.NewGuid(), postulacionId, programaId, cicloId, 2000m, "USD"), Web)));

        // 8. BecaActivadaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoBecaActivada,
            JsonSerializer.Serialize(new BecaActivadaV1(becaId, postulanteId, programaId, "2026-2"), Web)));

        // 9. BecaSuspendidaV1 (R26: Motivo y AccionRequerida)
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoBecaSuspendida,
            JsonSerializer.Serialize(new BecaSuspendidaV1(becaId, postulanteId, programaId, "ACADEMICA", new DateOnly(2026, 12, 1), "Constancia de matrícula pendiente", "Entregar la constancia de matrícula"), Web)));

        // 10. RevisionSuspensionAlcanzadaV1 -> aviso al coordinador
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoRevisionSuspensionAlcanzada,
            JsonSerializer.Serialize(new RevisionSuspensionAlcanzadaV1(becaId, postulanteId, programaId, Guid.NewGuid(), "Revisión", new DateOnly(2026, 12, 1)), Web)));

        // 11. BecaRevocadaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoBecaRevocada,
            JsonSerializer.Serialize(new BecaRevocadaV1(becaId, postulanteId, programaId, 500m, "USD"), Web)));

        // 12. ReporteAcademicoRegistradoV1 (tardío -> avisa coordinador)
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoReporteAcademicoRegistrado,
            JsonSerializer.Serialize(new ReporteAcademicoRegistradoV1(Guid.NewGuid(), becaId, "2026-2", 17.5m, 5, 0, "Regular", "REGULAR", "BECARIO", Tardio: true), Web)));

        // 13. ConsecuenciaPermanenciaAplicadaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoConsecuenciaPermanenciaAplicada,
            JsonSerializer.Serialize(new ConsecuenciaPermanenciaAplicadaV1(Guid.NewGuid(), becaId, "2026-2", ["Promedio"], "LLAMADO_ATENCION", "Mejora tu promedio", Ahora), Web)));

        // 14. RenovacionSolicitadaV1 -> avisa coordinador
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoRenovacionSolicitada,
            JsonSerializer.Serialize(new RenovacionSolicitadaV1(Guid.NewGuid(), becaId, postulanteId, programaId, "2027-1", null, false, 500m, "USD"), Web)));

        // 15. RenovacionAprobadaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoRenovacionAprobada,
            JsonSerializer.Serialize(new RenovacionAprobadaV1(Guid.NewGuid(), becaId, postulanteId, programaId, "2027-1", null, false, 500m, "USD"), Web)));

        // 16. RenovacionRechazadaV1
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoRenovacionRechazada,
            JsonSerializer.Serialize(new RenovacionRechazadaV1(Guid.NewGuid(), becaId, postulanteId, programaId, "2027-1", null, false, 500m, "USD"), Web)));

        var envios = await db.RegistrosEnvio.AsNoTracking().ToListAsync();
        Assert.Contains(envios, e => e.Hito == "OFERTA_EMITIDA" && e.Cuerpo.Contains($"/ofertas/{ofertaId}") && e.Cuerpo.Contains("hasta las 23:59 (UTC-4) del 10/01/2027"));
        Assert.Contains(envios, e => e.Hito == "BECA_SUSPENDIDA" && e.Cuerpo.Contains("Constancia de matrícula pendiente") && e.Cuerpo.Contains("Entregar la constancia de matrícula"));
        Assert.Contains(envios, e => e.Hito == "REVISION_SUSPENSION_ALCANZADA" && e.DestinatarioId == coordinadorId);
        Assert.Contains(envios, e => e.Hito == "REPORTE_ACADEMICO_TARDIO" && e.DestinatarioId == coordinadorId);
        Assert.Contains(envios, e => e.Hito == "RENOVACION_SOLICITADA" && e.DestinatarioId == coordinadorId);
        Assert.Contains(envios, e => e.Hito == "CONSECUENCIA_PERMANENCIA_APLICADA" && e.DestinatarioId == postulanteId);
        Assert.Contains(envios, e => e.Hito == "RENOVACION_APROBADA" && e.DestinatarioId == postulanteId);
        Assert.Contains(envios, e => e.Hito == "RENOVACION_RECHAZADA" && e.DestinatarioId == postulanteId);
        Assert.DoesNotContain(envios, e => e.Cuerpo.Contains("JUSTIFICACION_INTERNA_SECRETA"));
    }

    [Fact]
    public async Task DespachadorWorker_ReanudaPendientesTrasInterrupcion_Y_JobRecordatoriosDiariosEjecutaEnUtc4()
    {
        var programaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var becaId = Guid.NewGuid();

        using (var scope = _sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(programaId, Ahora);
            config.ActualizarDiasAnticipacion([7, 2], Ahora);
            await db.ConfiguracionesNotificacionPrograma.AddAsync(config);

            await db.NotifContactosUsuario.AddAsync(new ContactoUsuarioNotificacionEntidad
            {
                UsuarioId = becarioId,
                Correo = "pedro@ucab.edu.ve",
                TipoUsuario = "BECARIO",
                ActualizadoEnUtc = Ahora
            });

            // 2 envíos pendientes previos a una interrupción
            await db.RegistrosEnvio.AddRangeAsync(
                RegistroEnvio.CrearPendiente(programaId, becarioId, "pedro@ucab.edu.ve", "HITO_A", 0, Guid.NewGuid(), CanalNotificacionTipo.Correo, "Asunto A", "Cuerpo A", Ahora),
                RegistroEnvio.CrearPendiente(programaId, becarioId, "pedro@ucab.edu.ve", "HITO_B", 0, Guid.NewGuid(), CanalNotificacionTipo.Correo, "Asunto B", "Cuerpo B", Ahora));

            // Vencimiento activo a 7 días del 08/11/2026 (15/11/2026)
            await db.NotifVencimientosProyeccion.AddAsync(new VencimientoRecordatorioProyeccionEntidad
            {
                Id = Guid.NewGuid(),
                TipoPlazo = TipoPlazoRecordatorio.REPORTE_ACADEMICO,
                SujetoId = becaId,
                DestinatarioId = becarioId,
                ProgramaId = programaId,
                NombrePlazo = "Reporte académico 2026-2",
                FechaLimiteUtc4 = new DateOnly(2026, 11, 15),
                EstadoCaso = "Inactiva",
                Cumplido = false,
                ActualizadoEnUtc = Ahora
            });

            await db.SaveChangesAsync();
        }

        // Reanudación del worker
        var worker = new DespachadorNotificacionesWorker(
            _sp.GetRequiredService<ColaDespachoNotificacionesChannel>(),
            _sp.GetRequiredService<IServiceScopeFactory>(),
            _sp.GetRequiredService<IOptions<NotificacionesOptions>>(),
            NullLogger<DespachadorNotificacionesWorker>.Instance);

        var reanudados = await worker.ReanudarPendientesAsync();
        Assert.Equal(2, reanudados);

        // Ejecución del job diario de recordatorios
        using (var scope = _sp.CreateScope())
        {
            var job = scope.ServiceProvider.GetRequiredService<RecordatoriosDiariosHangfireJob>();
            var res = await job.EjecutarAsync();
            Assert.Equal(1, res.Entregados);

            // Re-ejecución idempotente
            var res2 = await job.EjecutarAsync();
            Assert.Equal(0, res2.EnviosCreados);
            Assert.Equal(1, res2.OmitidosPorIdempotencia);
        }

        var canalCorreo = _sp.GetRequiredService<CanalMemoriaPrueba>();
        Assert.Equal(3, canalCorreo.Enviados.Count);
    }

    [Fact]
    public async Task AdaptadoresCanal_ValidanConfiguracionYManejanFallos()
    {
        var smtpSinHost = new CorreoSmtpAdapter(
            Options.Create(new NotificacionesOptions { Smtp = new SmtpOptions { Host = "" } }),
            NullLogger<CorreoSmtpAdapter>.Instance);
        var resSmtp = await smtpSinHost.EnviarAsync(
            new MensajeNotificacion(Guid.NewGuid(), CanalNotificacionTipo.Correo, "a@b.com", "Asunto", "Cuerpo"));
        Assert.False(resSmtp.Exitoso);

        var smsOk = new SmsAdapter(
            Options.Create(new NotificacionesOptions()),
            NullLogger<SmsAdapter>.Instance);
        var resSmsOk = await smsOk.EnviarAsync(
            new MensajeNotificacion(Guid.NewGuid(), CanalNotificacionTipo.Sms, "+584141112233", "Asunto", "Cuerpo"));
        Assert.True(resSmsOk.Exitoso);

        var smsFallo = new SmsAdapter(
            Options.Create(new NotificacionesOptions { Sms = new SmsOptions { SimularFallo = true, MensajeFalloSimulado = "SMS caído" } }),
            NullLogger<SmsAdapter>.Instance);
        var resSmsFallo = await smsFallo.EnviarAsync(
            new MensajeNotificacion(Guid.NewGuid(), CanalNotificacionTipo.Sms, "+584141112233", "Asunto", "Cuerpo"));
        Assert.False(resSmsFallo.Exitoso);
        Assert.Equal("SMS caído", resSmsFallo.DetalleError);
    }

    private sealed class CanalMemoriaPrueba(CanalNotificacionTipo canal) : ICanalNotificacion
    {
        public CanalNotificacionTipo Canal { get; } = canal;
        public bool Fallar { get; set; }
        public List<MensajeNotificacion> Enviados { get; } = [];

        public Task<ResultadoEnvioCanal> EnviarAsync(MensajeNotificacion mensaje, CancellationToken ct = default)
        {
            Enviados.Add(mensaje);
            return Task.FromResult(new ResultadoEnvioCanal(!Fallar));
        }
    }

    private sealed class RelojPrueba(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
