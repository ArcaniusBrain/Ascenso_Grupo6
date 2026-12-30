using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Consultas;

public sealed class ConsultasPersistenciaTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 14, 0, 0, TimeSpan.Zero);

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
                ["Notificaciones:MaxReintentos"] = "1"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddComunicacionesReporteriaService(config, options => options.UseSqlite(_connection));

        var relojDesc = services.FirstOrDefault(d => d.ServiceType == typeof(IRelojNegocio));
        if (relojDesc is not null) services.Remove(relojDesc);
        services.AddSingleton<IRelojNegocio>(new RelojPruebaConsultas(Ahora));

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
    public async Task MapeoConsultaYMensajes_PersisteYRecargaConSujetoYTextoPlanoLiteral()
    {
        var autorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        const string textoConScript = "Consulta con <script>alert(1)</script> texto plano";

        Guid consultaId;
        using (var scope = _sp.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRepositorioConsultas>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnidadTrabajoComunicaciones>();

            var consulta = Consulta.Crear(
                autorId,
                "POSTULANTE",
                programaId,
                "Duda técnica",
                textoConScript,
                SujetoOpcional.Crear(TipoSujetoConsulta.POSTULACION, postulacionId),
                Ahora);
            consulta.Responder(Guid.NewGuid(), "COORDINADOR", "Respuesta oficial", Ahora.AddMinutes(5));
            consultaId = consulta.Id;

            await repo.AgregarAsync(consulta);
            await uow.GuardarCambiosAsync();
        }

        using (var scope = _sp.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRepositorioConsultas>();
            var cargada = await repo.ObtenerPorIdAsync(consultaId);

            Assert.NotNull(cargada);
            Assert.Equal(EstadoConsulta.RESPONDIDA, cargada!.Estado);
            Assert.Equal(2, cargada.Version);
            Assert.NotNull(cargada.Sujeto);
            Assert.Equal(TipoSujetoConsulta.POSTULACION, cargada.Sujeto!.Tipo);
            Assert.Equal(postulacionId, cargada.Sujeto.ReferenciaId);
            Assert.Equal(2, cargada.Mensajes.Count);
            Assert.Contains(cargada.Mensajes, m => m.Texto == textoConScript);
            Assert.Contains(cargada.Mensajes, m => m.Texto == "Respuesta oficial");
        }
    }

    [Fact]
    public async Task HU_32_1_Escenario_8_R30_BecaInactivadaV1_ActualizaCorrelacionAInactivaConIdempotenciaInbox()
    {
        var pedroId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();

        Assert.Contains(ManejadorEventosNotificaciones.EventoBecaInactivada, ManejadorEventosNotificaciones.RoutingKeysSoportadas);

        using var scope = _sp.CreateScope();
        var manejador = scope.ServiceProvider.GetRequiredService<ManejadorEventosNotificaciones>();
        var adaptadorReferencias = scope.ServiceProvider.GetRequiredService<IConsultaReferenciasConsultas>();
        var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();

        // Proyecta postulación previa (JSON plano)
        await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoPostulacionRecibida,
            JsonSerializer.Serialize(
                new PostulacionRecibidaV1(postulacionId, pedroId, programaId, Guid.NewGuid(), "2026-2", Guid.NewGuid(), "Ingeniería", Ahora),
                Web));

        // Proyecta BecaActivadaV1 (envelope) y luego BecaInactivadaV1 (envelope)
        await manejador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ManejadorEventosNotificaciones.EventoBecaActivada,
            JsonSerializer.Serialize(new IntegrationEventEnvelope<BecaActivadaV1>(
                Guid.NewGuid(),
                ManejadorEventosNotificaciones.EventoBecaActivada,
                1,
                becaId,
                Ahora,
                "S4",
                Guid.NewGuid(),
                Guid.NewGuid(),
                new BecaActivadaV1(becaId, pedroId, programaId, "2026-2")), Web));

        var eventoInactivacionId = Guid.NewGuid();
        var envelopeInactivada = new IntegrationEventEnvelope<BecaInactivadaV1>(
            eventoInactivacionId,
            ManejadorEventosNotificaciones.EventoBecaInactivada,
            1,
            becaId,
            Ahora.AddDays(30),
            "S4",
            Guid.NewGuid(),
            Guid.NewGuid(),
            new BecaInactivadaV1(becaId, pedroId, programaId, "No renovó a tiempo", "2026-2"));

        var resultado = await manejador.ProcesarEventoAsync(
            eventoInactivacionId,
            ManejadorEventosNotificaciones.EventoBecaInactivada,
            JsonSerializer.Serialize(envelopeInactivada, Web));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);

        // Idempotencia Inbox: reprocesar el mismo EventId se omite
        var duplicado = await manejador.ProcesarEventoAsync(
            eventoInactivacionId,
            ManejadorEventosNotificaciones.EventoBecaInactivada,
            JsonSerializer.Serialize(envelopeInactivada, Web));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, duplicado);

        var enInbox = await db.InboxMessages.CountAsync(x => x.EventId == eventoInactivacionId);
        Assert.Equal(1, enInbox);

        // ConsultaReferenciasLocalAdapter expone tanto la postulación como la beca en estado Inactiva (R30)
        var referencias = await adaptadorReferencias.ListarReferenciasPorUsuarioAsync(pedroId);
        Assert.Equal(2, referencias.Count);

        var refBeca = await adaptadorReferencias.ObtenerReferenciaAsync(TipoSujetoConsulta.BECA, becaId);
        Assert.NotNull(refBeca);
        Assert.Equal(pedroId, refBeca!.TitularUsuarioId);
        Assert.Equal(programaId, refBeca.ProgramaId);
        Assert.Equal("Inactiva", refBeca.EstadoActual);
    }

    [Fact]
    public async Task HU_32_2_Escenario_7_EscriturasSimultaneas_DisparanDbUpdateConcurrencyExceptionSinPerderRespuesta()
    {
        var autorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        Guid consultaId;

        using (var scopeSeed = _sp.CreateScope())
        {
            var repo = scopeSeed.ServiceProvider.GetRequiredService<IRepositorioConsultas>();
            var uow = scopeSeed.ServiceProvider.GetRequiredService<IUnidadTrabajoComunicaciones>();
            var consulta = Consulta.Crear(autorId, "POSTULANTE", programaId, "Duda", "¿Cuándo pagan?", null, Ahora);
            consultaId = consulta.Id;
            await repo.AgregarAsync(consulta);
            await uow.GuardarCambiosAsync();
        }

        // Dos coordinadores cargan la misma consulta en paralelo (Version = 1)
        using var scope1 = _sp.CreateScope();
        using var scope2 = _sp.CreateScope();

        var repo1 = scope1.ServiceProvider.GetRequiredService<IRepositorioConsultas>();
        var uow1 = scope1.ServiceProvider.GetRequiredService<IUnidadTrabajoComunicaciones>();
        var repo2 = scope2.ServiceProvider.GetRequiredService<IRepositorioConsultas>();
        var uow2 = scope2.ServiceProvider.GetRequiredService<IUnidadTrabajoComunicaciones>();

        var consulta1 = (await repo1.ObtenerPorIdAsync(consultaId))!;
        var consulta2 = (await repo2.ObtenerPorIdAsync(consultaId))!;
        Assert.Equal(1, consulta1.Version);
        Assert.Equal(1, consulta2.Version);

        // El primero guarda con éxito (Version -> 2)
        consulta1.Responder(Guid.NewGuid(), "COORDINADOR", "Respuesta coordinador 1", Ahora.AddMinutes(2));
        await uow1.GuardarCambiosAsync();

        // El segundo intenta guardar con versión obsoleta -> DbUpdateConcurrencyException
        consulta2.Responder(Guid.NewGuid(), "COORDINADOR", "Respuesta coordinador 2", Ahora.AddMinutes(3));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => uow2.GuardarCambiosAsync());

        // La primera respuesta sigue intacta y la versión es 2
        using var scopeVerify = _sp.CreateScope();
        var verificada = await scopeVerify.ServiceProvider
            .GetRequiredService<IRepositorioConsultas>()
            .ObtenerPorIdAsync(consultaId);
        Assert.NotNull(verificada);
        Assert.Equal(2, verificada!.Version);
        Assert.Equal(2, verificada.Mensajes.Count);
        Assert.Contains(verificada.Mensajes, m => m.Texto == "Respuesta coordinador 1");
        Assert.DoesNotContain(verificada.Mensajes, m => m.Texto == "Respuesta coordinador 2");
    }

    private sealed class RelojPruebaConsultas(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => ahora.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
