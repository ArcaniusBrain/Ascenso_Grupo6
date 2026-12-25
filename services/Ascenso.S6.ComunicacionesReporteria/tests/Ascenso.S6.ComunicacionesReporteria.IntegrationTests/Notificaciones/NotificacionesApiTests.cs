using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Notificaciones;

public sealed class NotificacionesApiTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task ConfiguracionNotificaciones_Responde401_403_422_Y_200()
    {
        await using var factory = new NotificacionesApiFactory();
        var client = factory.CreateClient();
        var progIng = Guid.NewGuid();
        var progSalud = Guid.NewGuid();

        // 401 sin autenticación
        var sinAuth = await client.GetAsync($"/api/v1/notificaciones/programas/{progIng}/configuracion");
        Assert.Equal(HttpStatusCode.Unauthorized, sinAuth.StatusCode);

        // 403 coordinador de otro programa con mensaje literal exacto
        var otroCoord = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Get,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion",
            "COORDINADOR",
            [progSalud]));
        Assert.Equal(HttpStatusCode.Forbidden, otroCoord.StatusCode);
        var body403 = await otroCoord.Content.ReadAsStringAsync();
        Assert.Contains("No tienes permiso para gestionar este programa.", body403);

        // 200 GET por defecto (correo siempre activo)
        var getOk = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Get,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion",
            "COORDINADOR",
            [progIng]));
        Assert.Equal(HttpStatusCode.OK, getOk.StatusCode);
        var dtoDefecto = await getOk.Content.ReadFromJsonAsync<ConfiguracionNotificacionProgramaDto>(Web);
        Assert.NotNull(dtoDefecto);
        Assert.True(dtoDefecto!.CorreoActivo);
        Assert.Empty(dtoDefecto.CanalesAdicionales);

        // 422 intentar desactivar correo
        var desactivarCorreo = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Put,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion/canales",
            "COORDINADOR",
            [progIng],
            new ActualizarCanalesNotificacionRequest(IncluirCorreo: false, [CanalNotificacionTipo.Sms])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, desactivarCorreo.StatusCode);
        var bodyCorreo = await desactivarCorreo.Content.ReadAsStringAsync();
        Assert.Contains("El correo electrónico es el canal mínimo y no se puede desactivar.", bodyCorreo);

        // 200 activar SMS
        var activarSms = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Put,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion/canales",
            "COORDINADOR",
            [progIng],
            new ActualizarCanalesNotificacionRequest(IncluirCorreo: true, [CanalNotificacionTipo.Sms])));
        Assert.Equal(HttpStatusCode.OK, activarSms.StatusCode);
        var dtoSms = await activarSms.Content.ReadFromJsonAsync<ConfiguracionNotificacionProgramaDto>(Web);
        Assert.Equal([CanalNotificacionTipo.Sms], dtoSms!.CanalesAdicionales);
        Assert.Equal(1, dtoSms.Version);

        // 422 recordatorio con 0 días o negativo
        var recCero = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Put,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion/recordatorios",
            "COORDINADOR",
            [progIng],
            new ActualizarRecordatoriosProgramaRequest([0])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, recCero.StatusCode);
        var bodyRec = await recCero.Content.ReadAsStringAsync();
        Assert.Contains("Indica cuántos días antes del vencimiento se envía el recordatorio.", bodyRec);

        // 200 configurar recordatorios [7, 2]
        var recOk = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Put,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion/recordatorios",
            "COORDINADOR",
            [progIng],
            new ActualizarRecordatoriosProgramaRequest([2, 7])));
        Assert.Equal(HttpStatusCode.OK, recOk.StatusCode);
        var dtoRec = await recOk.Content.ReadFromJsonAsync<ConfiguracionNotificacionProgramaDto>(Web);
        Assert.Equal([7, 2], dtoRec!.DiasAnticipacionRecordatorio);
        Assert.Equal(2, dtoRec.Version);
    }

    [Fact]
    public async Task EnviosMasivos_ReintentoYRegistros_Responden202Y200()
    {
        await using var factory = new NotificacionesApiFactory();
        var client = factory.CreateClient();
        var progIng = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var destId = Guid.NewGuid();

        var postMasivo = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/notificaciones/envios-masivos",
            "COORDINADOR",
            [progIng],
            new IniciarEnvioMasivoCicloRequest(
                progIng,
                cicloId,
                "Becas Ingeniería 2026-2",
                "RESULTADO_EVALUACION_CICLO",
                [new DestinatarioEnvioMasivoDto(destId, Guid.NewGuid(), "María", "Preseleccionada")])));

        Assert.Equal(HttpStatusCode.Accepted, postMasivo.StatusCode);
        var resMasivo = await postMasivo.Content.ReadFromJsonAsync<ResultadoEnvioMasivoDto>(Web);
        Assert.NotNull(resMasivo?.LoteId);
        Assert.Equal(1, resMasivo!.EnviosEncolados);

        var postReintento = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/notificaciones/envios-masivos/{resMasivo.LoteId}/reintentar-fallidos",
            "COORDINADOR",
            [progIng],
            new ReintentarEnviosFallidosRequest(progIng)));
        Assert.Equal(HttpStatusCode.Accepted, postReintento.StatusCode);

        var getRegistros = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Get,
            $"/api/v1/notificaciones/registros?programaId={progIng}&loteId={resMasivo.LoteId}",
            "COORDINADOR",
            [progIng]));
        Assert.Equal(HttpStatusCode.OK, getRegistros.StatusCode);
        var registros = await getRegistros.Content.ReadFromJsonAsync<IReadOnlyList<RegistroEnvioDto>>(Web);
        Assert.NotNull(registros);
        Assert.Single(registros!);
    }

    [Fact]
    public async Task ConflictoDeConcurrencia_ADR25_Responde409()
    {
        await using var factory = new NotificacionesApiFactory(simularConcurrencia: true);
        var client = factory.CreateClient();
        var progIng = Guid.NewGuid();

        var resp = await client.SendAsync(NotificacionesApiFactory.Solicitud(
            HttpMethod.Put,
            $"/api/v1/notificaciones/programas/{progIng}/configuracion/canales",
            "COORDINADOR",
            [progIng],
            new ActualizarCanalesNotificacionRequest(IncluirCorreo: true, [CanalNotificacionTipo.Sms])));

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("CONCURRENCIA_CONFLICTO", body);
    }

    private sealed class NotificacionesApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_notif_{Guid.NewGuid():N}.db");
        private readonly bool _simularConcurrencia;

        public NotificacionesApiFactory(bool simularConcurrencia = false)
        {
            _simularConcurrencia = simularConcurrencia;
            SQLitePCL.Batteries_V2.Init();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Hangfire:Habilitado"] = "false",
                    ["Notificaciones:MaxReintentos"] = "1"
                });
            });

            builder.ConfigureServices(services =>
            {
                var connectionString = $"Data Source={_dbPath};Default Timeout=5";
                services.RemoveAll<DbContextOptions<ComunicacionesDbContext>>();
                services.RemoveAll<ComunicacionesDbContext>();
                services.AddDbContext<ComunicacionesDbContext>(options => options.UseSqlite(connectionString));

                services.RemoveAll<ICanalNotificacion>();
                services.AddSingleton<ICanalNotificacion>(new CanalStubExitoso(CanalNotificacionTipo.Correo));
                services.AddSingleton<ICanalNotificacion>(new CanalStubExitoso(CanalNotificacionTipo.Sms));

                if (_simularConcurrencia)
                {
                    services.RemoveAll<IUnidadTrabajoComunicaciones>();
                    services.AddScoped<IUnidadTrabajoComunicaciones, UnidadTrabajoConcurrenciaFalsa>();
                }

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Database.EnsureCreated();
            });
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            SqliteConnection.ClearAllPools();
            foreach (var archivo in new[] { _dbPath, $"{_dbPath}-wal", $"{_dbPath}-shm" })
            {
                try { File.Delete(archivo); } catch (IOException) { }
            }
        }

        public static HttpRequestMessage Solicitud(
            HttpMethod metodo,
            string ruta,
            string? rol,
            Guid[]? programas = null,
            object? cuerpo = null)
        {
            var req = new HttpRequestMessage(metodo, ruta);
            if (rol is not null)
            {
                req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
                req.Headers.Add("X-Actor-Rol", rol);
            }

            if (programas is { Length: > 0 })
            {
                req.Headers.Add("X-Actor-Programas", string.Join(",", programas));
            }

            if (cuerpo is not null)
            {
                req.Content = JsonContent.Create(cuerpo);
            }

            return req;
        }
    }

    private sealed class CanalStubExitoso(CanalNotificacionTipo canal) : ICanalNotificacion
    {
        public CanalNotificacionTipo Canal { get; } = canal;
        public Task<ResultadoEnvioCanal> EnviarAsync(MensajeNotificacion mensaje, CancellationToken ct = default) =>
            Task.FromResult(new ResultadoEnvioCanal(true));
    }

    private sealed class UnidadTrabajoConcurrenciaFalsa : IUnidadTrabajoComunicaciones
    {
        public Task<int> GuardarCambiosAsync(CancellationToken ct = default) =>
            throw new DbUpdateConcurrencyException("Conflicto simulado ADR-25");
    }
}
