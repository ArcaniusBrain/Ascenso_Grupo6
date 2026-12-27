using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Consultas;

public sealed class ConsultasApiTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private const char RecordSeparator = '\u001e';

    [Fact]
    public async Task HU_32_1_Escenarios_1_3_4_5_6_7_8_Y_R44_FlujoHttpCompleto()
    {
        await using var factory = new ConsultasApiFactory();
        var client = factory.CreateClient();

        var mariaId = Guid.NewGuid();
        var jorgeSinRefsId = Guid.NewGuid();
        var pedroId = Guid.NewGuid();
        var luciaId = Guid.NewGuid();
        var progIng = Guid.NewGuid();
        var progSalud = Guid.NewGuid();
        var progArtes = Guid.NewGuid();

        var postMaria = Guid.NewGuid();
        var becaInactivaPedro = Guid.NewGuid();
        var beca1Lucia = Guid.NewGuid();
        var beca2Lucia = Guid.NewGuid();
        var post3Lucia = Guid.NewGuid();

        await factory.SembrarReferenciasAsync(
            new CorrelacionReferenciaNotificacionEntidad
            {
                TipoReferencia = "POSTULACION",
                ReferenciaId = postMaria,
                PostulanteId = mariaId,
                ProgramaId = progIng,
                EstadoActual = "EnEvaluacion",
                ActualizadoEnUtc = DateTimeOffset.UtcNow
            },
            new CorrelacionReferenciaNotificacionEntidad
            {
                TipoReferencia = "BECA",
                ReferenciaId = becaInactivaPedro,
                PostulanteId = pedroId,
                ProgramaId = progIng,
                EstadoActual = "Inactiva",
                ActualizadoEnUtc = DateTimeOffset.UtcNow
            },
            new CorrelacionReferenciaNotificacionEntidad
            {
                TipoReferencia = "BECA",
                ReferenciaId = beca1Lucia,
                PostulanteId = luciaId,
                ProgramaId = progIng,
                EstadoActual = "Activa",
                ActualizadoEnUtc = DateTimeOffset.UtcNow
            },
            new CorrelacionReferenciaNotificacionEntidad
            {
                TipoReferencia = "BECA",
                ReferenciaId = beca2Lucia,
                PostulanteId = luciaId,
                ProgramaId = progSalud,
                EstadoActual = "Activa",
                ActualizadoEnUtc = DateTimeOffset.UtcNow
            },
            new CorrelacionReferenciaNotificacionEntidad
            {
                TipoReferencia = "POSTULACION",
                ReferenciaId = post3Lucia,
                PostulanteId = luciaId,
                ProgramaId = progArtes,
                EstadoActual = "Recibida",
                ActualizadoEnUtc = DateTimeOffset.UtcNow
            });

        // 401 sin autenticación
        var sinAuth = await client.GetAsync("/api/v1/consultas");
        Assert.Equal(HttpStatusCode.Unauthorized, sinAuth.StatusCode);

        // HU-32.1 Escenario 3: Jorge sin postulaciones ni becas -> 422 con mensaje literal
        var respJorge = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            jorgeSinRefsId,
            "POSTULANTE",
            cuerpo: new RegistrarConsultaRequest("Duda", "¿Cómo me postulo?")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respJorge.StatusCode);
        var bodyJorge = await respJorge.Content.ReadAsStringAsync();
        Assert.Contains("Para enviar una consulta necesitas tener una postulación o una beca.", bodyJorge);

        // HU-32.1 Escenario 6: Mensaje vacío -> 422
        var respVacio = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            mariaId,
            "POSTULANTE",
            cuerpo: new RegistrarConsultaRequest(
                "Duda",
                "   ",
                new SujetoConsultaDto(TipoSujetoConsulta.POSTULACION, postMaria))));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respVacio.StatusCode);

        // HU-32.1 Escenario 4: María intenta asociar la beca de Pedro -> 403
        var respAjena = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            mariaId,
            "POSTULANTE",
            cuerpo: new RegistrarConsultaRequest(
                "Intento ajeno",
                "Consulta sobre beca de Pedro",
                new SujetoConsultaDto(TipoSujetoConsulta.BECA, becaInactivaPedro))));
        Assert.Equal(HttpStatusCode.Forbidden, respAjena.StatusCode);

        // HU-32.1 Escenario 1 y 5: María crea consulta asociada a su postulación con <script> en texto plano -> 201
        const string textoConScript = "¿Cuándo sabré el resultado? <script>alert('xss')</script>";
        var respMaria = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            mariaId,
            "POSTULANTE",
            cuerpo: new RegistrarConsultaRequest(
                "Resultados Ingeniería",
                textoConScript,
                new SujetoConsultaDto(TipoSujetoConsulta.POSTULACION, postMaria))));
        Assert.Equal(HttpStatusCode.Created, respMaria.StatusCode);
        var consultaMaria = await respMaria.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web);
        Assert.NotNull(consultaMaria);
        Assert.Equal(EstadoConsulta.ABIERTA, consultaMaria!.Estado);
        Assert.Equal(1, consultaMaria.Version);
        Assert.Equal(textoConScript, consultaMaria.Mensajes[0].Texto);

        // R44: María crea consulta sin sujeto específico -> 201 con sujeto nulo
        var respSinSujeto = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            mariaId,
            "POSTULANTE",
            cuerpo: new RegistrarConsultaRequest("Consulta general", "¿Cuál es el horario de atención?")));
        Assert.Equal(HttpStatusCode.Created, respSinSujeto.StatusCode);
        var consultaSinSujeto = await respSinSujeto.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web);
        Assert.Null(consultaSinSujeto!.Sujeto);

        // HU-32.1 Escenario 8 (R30): Pedro crea consulta sobre su beca en estado Inactiva -> 201
        var respPedro = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            pedroId,
            "BECARIO",
            cuerpo: new RegistrarConsultaRequest(
                "Reactivación de beca",
                "¿Qué datos me faltan para reactivar mi beca?",
                new SujetoConsultaDto(TipoSujetoConsulta.BECA, becaInactivaPedro))));
        Assert.Equal(HttpStatusCode.Created, respPedro.StatusCode);
        var consultaPedro = await respPedro.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web);
        Assert.Equal(TipoSujetoConsulta.BECA, consultaPedro!.Sujeto!.Tipo);
        Assert.Equal(becaInactivaPedro, consultaPedro.Sujeto.ReferenciaId);

        // HU-32.1 Escenario 7: Lucía elige una de sus 3 referencias propias -> 201 asociada solo a la elegida
        var respLucia = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            luciaId,
            "BECARIO",
            cuerpo: new RegistrarConsultaRequest(
                "Postulación en Artes",
                "Consulta sobre mi nueva postulación",
                new SujetoConsultaDto(TipoSujetoConsulta.POSTULACION, post3Lucia))));
        Assert.Equal(HttpStatusCode.Created, respLucia.StatusCode);
        var consultaLucia = await respLucia.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web);
        Assert.Equal(progArtes, consultaLucia!.ProgramaId);
        Assert.Equal(post3Lucia, consultaLucia.Sujeto!.ReferenciaId);

        // Bandeja de María muestra únicamente sus 2 consultas
        var bandejaMariaResp = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Get,
            "/api/v1/consultas?pagina=1&tamanoPagina=10",
            mariaId,
            "POSTULANTE"));
        Assert.Equal(HttpStatusCode.OK, bandejaMariaResp.StatusCode);
        var bandejaMaria = await bandejaMariaResp.Content.ReadFromJsonAsync<BandejaConsultasPaginadaDto>(Web);
        Assert.Equal(2, bandejaMaria!.Total);
        Assert.All(bandejaMaria.Items, i => Assert.Equal(mariaId, i.AutorUsuarioId));
    }

    [Fact]
    public async Task HU_32_2_Escenarios_1_A_8_Coordinador_Concurrencia_Y_SignalRTiempoReal()
    {
        await using var factory = new ConsultasApiFactory();
        var client = factory.CreateClient();

        var mariaId = Guid.NewGuid();
        var coordIngId = Guid.NewGuid();
        var coordIng2Id = Guid.NewGuid();
        var carlaSaludId = Guid.NewGuid();
        var progIng = Guid.NewGuid();
        var progSalud = Guid.NewGuid();
        var postMaria = Guid.NewGuid();

        await factory.SembrarReferenciasAsync(new CorrelacionReferenciaNotificacionEntidad
        {
            TipoReferencia = "POSTULACION",
            ReferenciaId = postMaria,
            PostulanteId = mariaId,
            ProgramaId = progIng,
            EstadoActual = "EnEvaluacion",
            ActualizadoEnUtc = DateTimeOffset.UtcNow
        });

        // María crea consulta en Ingeniería
        var crearResp = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            "/api/v1/consultas",
            mariaId,
            "POSTULANTE",
            cuerpo: new RegistrarConsultaRequest(
                "Duda Ingeniería",
                "¿Cuándo sabré el resultado?",
                new SujetoConsultaDto(TipoSujetoConsulta.POSTULACION, postMaria))));
        Assert.Equal(HttpStatusCode.Created, crearResp.StatusCode);
        var creada = (await crearResp.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web))!;

        // HU-32.2 Escenarios 6 y 8: Carla (Becas Salud) ve bandeja vacía y no ve la consulta de Ingeniería
        var bandejaCarlaResp = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Get,
            "/api/v1/consultas",
            carlaSaludId,
            "COORDINADOR",
            [progSalud]));
        Assert.Equal(HttpStatusCode.OK, bandejaCarlaResp.StatusCode);
        var bandejaCarla = await bandejaCarlaResp.Content.ReadFromJsonAsync<BandejaConsultasPaginadaDto>(Web);
        Assert.Empty(bandejaCarla!.Items);
        Assert.Equal(0, bandejaCarla.Total);

        // HU-32.2 Escenario 5: Carla intenta abrir, responder o cerrar consulta de Ingeniería -> 403 con mensaje literal
        var abrirCarla = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Get,
            $"/api/v1/consultas/{creada.ConsultaId}",
            carlaSaludId,
            "COORDINADOR",
            [progSalud]));
        Assert.Equal(HttpStatusCode.Forbidden, abrirCarla.StatusCode);
        Assert.Contains("No tienes permiso para gestionar este programa.", await abrirCarla.Content.ReadAsStringAsync());

        var responderCarla = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/consultas/{creada.ConsultaId}/responder",
            carlaSaludId,
            "COORDINADOR",
            [progSalud],
            new ResponderConsultaRequest("Intento no autorizado")));
        Assert.Equal(HttpStatusCode.Forbidden, responderCarla.StatusCode);
        Assert.Contains("No tienes permiso para gestionar este programa.", await responderCarla.Content.ReadAsStringAsync());

        var cerrarCarla = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/consultas/{creada.ConsultaId}/cerrar",
            carlaSaludId,
            "COORDINADOR",
            [progSalud]));
        Assert.Equal(HttpStatusCode.Forbidden, cerrarCarla.StatusCode);
        Assert.Contains("No tienes permiso para gestionar este programa.", await cerrarCarla.Content.ReadAsStringAsync());

        // 404 para consulta inexistente
        var noExiste = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Get,
            $"/api/v1/consultas/{Guid.NewGuid()}",
            coordIngId,
            "COORDINADOR",
            [progIng]));
        Assert.Equal(HttpStatusCode.NotFound, noExiste.StatusCode);

        // HU-32.2 Escenario 4: respuesta vacía del coordinador -> 422 con mensaje literal
        var respVacia = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/consultas/{creada.ConsultaId}/responder",
            coordIngId,
            "COORDINADOR",
            [progIng],
            new ResponderConsultaRequest("   ", VersionEsperada: 1)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respVacia.StatusCode);
        Assert.Contains("Escribe una respuesta antes de enviarla.", await respVacia.Content.ReadAsStringAsync());

        // HU-32.2 Escenario 2: María se conecta a SignalR (/hubs/comunicaciones) y se une a su consulta
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = req =>
        {
            req.Headers["X-Actor-Usuario-Id"] = mariaId.ToString();
            req.Headers["X-Actor-Rol"] = "POSTULANTE";
        };

        using var socket = await wsClient.ConnectAsync(new Uri("ws://localhost/hubs/comunicaciones"), CancellationToken.None);
        await EnviarFrameSignalRAsync(socket, "{\"protocol\":\"json\",\"version\":1}");
        var handshakeResp = await RecibirFrameSignalRAsync(socket);
        Assert.Equal("{}", handshakeResp);

        await EnviarFrameSignalRAsync(
            socket,
            $"{{\"type\":1,\"invocationId\":\"1\",\"target\":\"UnirseAConsulta\",\"arguments\":[\"{creada.ConsultaId}\"]}}");
        var joinResp = await RecibirFrameSignalRAsync(socket);
        Assert.Contains("\"type\":3", joinResp);
        Assert.Contains("\"invocationId\":\"1\"", joinResp);

        // HU-32.2 Escenario 1 y 2: Coordinador de Ingeniería responde -> 200 y María recibe aviso en tiempo real
        var respOk = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/consultas/{creada.ConsultaId}/responder",
            coordIngId,
            "COORDINADOR",
            [progIng],
            new ResponderConsultaRequest("Los resultados se publican el viernes 20.", VersionEsperada: 1)));
        Assert.Equal(HttpStatusCode.OK, respOk.StatusCode);
        var respondida = (await respOk.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web))!;
        Assert.Equal(EstadoConsulta.RESPONDIDA, respondida.Estado);
        Assert.Equal(2, respondida.Version);
        Assert.Equal(2, respondida.Mensajes.Count);

        var frameRespuesta = await RecibirFrameSignalRAsync(socket);
        Assert.Contains("RespuestaRegistrada", frameRespuesta);
        Assert.Contains("Los resultados se publican el viernes 20.", frameRespuesta);

        // HU-32.2 Escenario 7: Segundo coordinador intenta responder con versión obsoleta (1) -> 409 Conflict
        var respConflicto = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/consultas/{creada.ConsultaId}/responder",
            coordIng2Id,
            "COORDINADOR",
            [progIng],
            new ResponderConsultaRequest("Respuesta con versión vieja", VersionEsperada: 1)));
        Assert.Equal(HttpStatusCode.Conflict, respConflicto.StatusCode);
        Assert.Contains("CONCURRENCIA_CONFLICTO", await respConflicto.Content.ReadAsStringAsync());

        // HU-32.2 Escenario 3: Coordinador cierra consulta -> 200, estado CERRADA y aviso SignalR
        var cerrarOk = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Post,
            $"/api/v1/consultas/{creada.ConsultaId}/cerrar",
            coordIngId,
            "COORDINADOR",
            [progIng],
            new CerrarConsultaRequest(VersionEsperada: 2)));
        Assert.Equal(HttpStatusCode.OK, cerrarOk.StatusCode);
        var cerrada = (await cerrarOk.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web))!;
        Assert.Equal(EstadoConsulta.CERRADA, cerrada.Estado);
        Assert.Equal(3, cerrada.Version);
        Assert.NotNull(cerrada.CerradaEnUtc);

        var frameCierre = await RecibirFrameSignalRAsync(socket);
        Assert.Contains("ConsultaCerrada", frameCierre);
        Assert.Contains("CERRADA", frameCierre);

        // María también ve la consulta como CERRADA al consultar el detalle
        var detalleMariaResp = await client.SendAsync(ConsultasApiFactory.Solicitud(
            HttpMethod.Get,
            $"/api/v1/consultas/{creada.ConsultaId}",
            mariaId,
            "POSTULANTE"));
        Assert.Equal(HttpStatusCode.OK, detalleMariaResp.StatusCode);
        var detalleMaria = (await detalleMariaResp.Content.ReadFromJsonAsync<DetalleConsultaDto>(Web))!;
        Assert.Equal(EstadoConsulta.CERRADA, detalleMaria.Estado);

        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "fin", CancellationToken.None);
    }

    private static async Task EnviarFrameSignalRAsync(WebSocket socket, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json + RecordSeparator);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static async Task<string> RecibirFrameSignalRAsync(WebSocket socket)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var buffer = new byte[8192];
        var sb = new StringBuilder();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cts.Token);
            sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            var contenido = sb.ToString();
            var idx = contenido.IndexOf(RecordSeparator);
            if (idx >= 0)
            {
                return contenido[..idx];
            }
        }
    }

    private sealed class ConsultasApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_consultas_{Guid.NewGuid():N}.db");

        public ConsultasApiFactory()
        {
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

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Database.EnsureCreated();
            });
        }

        public async Task SembrarReferenciasAsync(params CorrelacionReferenciaNotificacionEntidad[] referencias)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            db.NotifCorrelacionReferencias.AddRange(referencias);
            await db.SaveChangesAsync();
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
            Guid usuarioId,
            string rol,
            Guid[]? programas = null,
            object? cuerpo = null)
        {
            var req = new HttpRequestMessage(metodo, ruta);
            req.Headers.Add("X-Actor-Usuario-Id", usuarioId.ToString());
            req.Headers.Add("X-Actor-Rol", rol);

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
}
