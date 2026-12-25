using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Auditoria;

public sealed class AuditoriaApiTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 10, 1, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SinAutenticar_Responde401_Y_SinMongoDb_Responde503()
    {
        await using var factory = new AuditoriaApiFactory(lecturaEnMemoria: false);
        using var cliente = factory.CreateClient();

        var sinAuth = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", rol: null,
            cuerpo: new { tipo = "USO_FONDOS" }));
        Assert.Equal(HttpStatusCode.Unauthorized, sinAuth.StatusCode);

        var sinMongo = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", rol: "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS" }));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, sinMongo.StatusCode);
        var cuerpo = await sinMongo.Content.ReadAsStringAsync();
        Assert.Contains("LECTURA_NO_DISPONIBLE", cuerpo);
    }

    [Theory]
    [InlineData("COORDINADOR")]
    [InlineData("FINANZAS")]
    [InlineData("BECARIO")]
    [InlineData("EVALUADOR")]
    [InlineData("ENLACE_UNIVERSIDAD")]
    public async Task HU36_1_Escenario8_FA1_RolesNoAutorizados_Reciben403EnLos3Endpoints(string rol)
    {
        await using var factory = new AuditoriaApiFactory();
        using var cliente = factory.CreateClient();
        var expId = Guid.NewGuid();

        var post = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", rol,
            cuerpo: new { tipo = "USO_FONDOS" }));
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);

        var getEstado = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expId}", rol));
        Assert.Equal(HttpStatusCode.Forbidden, getEstado.StatusCode);

        var getArchivo = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expId}/archivo", rol));
        Assert.Equal(HttpStatusCode.Forbidden, getArchivo.StatusCode);
    }

    [Fact]
    public async Task HU36_1_Escenario7_FA2_ProgramaInexistente_Y_Escenario5_FA4_SinDecisiones()
    {
        await using var factory = new AuditoriaApiFactory();
        using var cliente = factory.CreateClient();
        var programaConocido = Guid.NewGuid();
        factory.Auditoria!.RegistrarProgramaConocido(programaConocido);

        var respInexistente = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS", programaId = Guid.NewGuid().ToString() }));
        Assert.Equal(HttpStatusCode.NotFound, respInexistente.StatusCode);
        Assert.Contains("El programa indicado no existe.", await respInexistente.Content.ReadAsStringAsync());

        var respInvalido = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS", programaId = "id-invalido" }));
        Assert.Equal(HttpStatusCode.NotFound, respInvalido.StatusCode);
        Assert.Contains("El programa indicado no existe.", await respInvalido.Content.ReadAsStringAsync());

        var respSinDecisiones = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "REGISTRO_DECISIONES", programaId = programaConocido.ToString() }));
        Assert.Equal(HttpStatusCode.NotFound, respSinDecisiones.StatusCode);
        Assert.Contains("No hay decisiones registradas para exportar.", await respSinDecisiones.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HU36_1_Escenario1_Escenario2_UsoFondos_CsvBomYJson()
    {
        await using var factory = new AuditoriaApiFactory();
        using var cliente = factory.CreateClient();
        var reloj = new RelojSistemaCaracas();
        var proyectorEf = new ProyectorEstadoFinanciero(factory.Financiero!, reloj);
        var proyectorAud = new ProyectorAuditoriaDecisiones(factory.Auditoria!, reloj);

        var programaConPagos = Guid.NewGuid();
        var programaSinPagos = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();
        var pagoFallidoId = Guid.NewGuid();

        // Programa con fondos, desembolso confirmado (8k) y pago fallido (2k, excluido del total desembolsado)
        // 40k aporte, 28k otorgado, 8k desembolsado -> 20k comprometido, 12k disponible
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "AporteRegistrado.v1",
            JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "D", programaConPagos, "2026-2", 40_000m, "USD", T0), Web), T0);
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "OfertaAceptada.v1",
            JsonSerializer.Serialize(new OfertaAceptadaV1(ofertaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaConPagos, Guid.NewGuid(), "2026-2", 28_000m, "USD"), Web), T0);
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(becaId, programaConPagos, Guid.NewGuid(), pagoId, 8_000m, "USD", "BECARIO", new DateOnly(2026, 10, 5), "2026-2"), Web), T0.AddDays(1));
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(becaId, programaConPagos, Guid.NewGuid(), pagoFallidoId, 2_000m, "USD", "BECARIO", new DateOnly(2026, 10, 8), "2026-2"), Web), T0.AddDays(2));
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "PagoFallido.v1",
            JsonSerializer.Serialize(new PagoFallidoV1(becaId, Guid.NewGuid(), pagoFallidoId, "Cuenta rechazada", "2026-2"), Web), T0.AddDays(3));
        factory.Auditoria!.RegistrarProgramaConocido(programaConPagos);

        var decPago = Guid.NewGuid();
        await proyectorAud.ProcesarEventoAsync(decPago, "DecisionRegistradaV1",
            JsonSerializer.Serialize(new DecisionRegistradaV1(
                decPago, "PAGO_REGISTRADO", "BECA", becaId.ToString("D"), programaConPagos, Guid.NewGuid(),
                Guid.NewGuid(), "FINANZAS", false, T0.AddHours(20), "Pago mensual", "Pendiente", "Registrado", "S4",
                JsonSerializer.Serialize(new { pagoId, metodo = "Transferencia" }, Web)), Web));

        // Programa sin desembolsos
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "AporteRegistrado.v1",
            JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "D", programaSinPagos, "2026-2", 15_000m, "USD", T0), Web), T0);
        factory.Auditoria.RegistrarProgramaConocido(programaSinPagos);

        // Solicitar CSV por defecto para programaConPagos
        var postCsv = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS", programaId = programaConPagos.ToString() }));
        Assert.Equal(HttpStatusCode.Accepted, postCsv.StatusCode);
        var expCsv = await postCsv.Content.ReadFromJsonAsync<JsonElement>(Web);
        var expCsvId = expCsv.GetProperty("exportacionId").GetGuid();

        await EsperarEstadoAsync(cliente, expCsvId, "LISTO");
        var archivoCsv = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expCsvId}/archivo", "DIRECCION"));
        Assert.Equal(HttpStatusCode.OK, archivoCsv.StatusCode);
        var bytesCsv = await archivoCsv.Content.ReadAsByteArrayAsync();
        Assert.Equal(0xEF, bytesCsv[0]);
        Assert.Equal(0xBB, bytesCsv[1]);
        Assert.Equal(0xBF, bytesCsv[2]);
        var textoCsv = Encoding.UTF8.GetString(bytesCsv, 3, bytesCsv.Length - 3);
        Assert.Contains("20000,00", textoCsv);
        Assert.Contains("8000,00", textoCsv);
        Assert.Contains("12000,00", textoCsv);
        Assert.Contains("Transferencia", textoCsv);
        Assert.Contains("BECARIO", textoCsv);
        Assert.Contains(pagoFallidoId.ToString("D"), textoCsv);
        Assert.Contains("FALLIDO", textoCsv);
        Assert.Contains($"RESUMEN_PROGRAMA;{programaConPagos:D};USD;40000,00;20000,00;8000,00;12000,00", textoCsv);

        // Solicitar JSON para programaSinPagos
        var postJson = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS", programaId = programaSinPagos.ToString(), formato = "JSON" }));
        Assert.Equal(HttpStatusCode.Accepted, postJson.StatusCode);
        var expJsonId = (await postJson.Content.ReadFromJsonAsync<JsonElement>(Web)).GetProperty("exportacionId").GetGuid();

        await EsperarEstadoAsync(cliente, expJsonId, "LISTO");
        var archivoJson = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expJsonId}/archivo", "DIRECCION"));
        var textoJson = await archivoJson.Content.ReadAsStringAsync();
        Assert.Contains("Sin desembolsos registrados", textoJson);
    }

    [Fact]
    public async Task HU36_1_Escenario4_Escenario6_Decisiones_Inmutabilidad_Y_Escenario9_EnPreparacion()
    {
        await using var factory = new AuditoriaApiFactory(desactivarWorkerExportacion: true);
        using var cliente = factory.CreateClient();
        var proyectorAud = new ProyectorAuditoriaDecisiones(factory.Auditoria!, new RelojSistemaCaracas());
        var programaId = Guid.NewGuid();
        var decId = Guid.NewGuid();

        await proyectorAud.ProcesarEventoAsync(decId, "DecisionRegistradaV1",
            JsonSerializer.Serialize(new DecisionRegistradaV1(
                decId, "SUSPENSION", "BECA", Guid.NewGuid().ToString("D"), programaId, Guid.NewGuid(),
                Guid.NewGuid(), "COORDINADOR", false, T0, "Falta constancia", "Activa", "Suspendida", "S4", null), Web));

        var post = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "REGISTRO_DECISIONES", programaId = programaId.ToString(), formato = "JSON" }));
        Assert.Equal(HttpStatusCode.Accepted, post.StatusCode);
        var exp = await post.Content.ReadFromJsonAsync<JsonElement>(Web);
        var expId = exp.GetProperty("exportacionId").GetGuid();
        Assert.Equal("PREPARANDO", exp.GetProperty("estado").GetString());
        Assert.Equal("La exportación se está generando.", exp.GetProperty("mensajeEstado").GetString());

        // Otra vista responde sin bloquearse
        var health = await cliente.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        // Descarga mientras está PREPARANDO -> 409
        var descargaTemprana = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expId}/archivo", "DIRECCION"));
        Assert.Equal(HttpStatusCode.Conflict, descargaTemprana.StatusCode);
        Assert.Contains("EXPORTACION_NO_LISTA", await descargaTemprana.Content.ReadAsStringAsync());

        // Decisiones siguen intactas
        var despues = await factory.Auditoria!.ConsultarDecisionesAsync(programaId);
        Assert.Single(despues);
        Assert.Equal("Falta constancia", despues[0].Justificacion);
    }

    [Fact]
    public async Task HU36_1_Escenario3_FA6_FalloWorker_NoEntregaArchivoIncompleto()
    {
        await using var factory = new AuditoriaApiFactory();
        using var cliente = factory.CreateClient();
        var programaId = Guid.NewGuid();
        factory.Auditoria!.RegistrarProgramaConocido(programaId);
        factory.Auditoria.SimularFalloCargaFondos = true;

        var post = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS", programaId = programaId.ToString() }));
        Assert.Equal(HttpStatusCode.Accepted, post.StatusCode);
        var expId = (await post.Content.ReadFromJsonAsync<JsonElement>(Web)).GetProperty("exportacionId").GetGuid();

        var estado = await EsperarEstadoAsync(cliente, expId, "FALLIDO");
        Assert.Equal("No se pudo generar la exportación. Intenta de nuevo.", estado.GetProperty("mensajeEstado").GetString());

        var archivo = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expId}/archivo", "DIRECCION"));
        Assert.Equal(HttpStatusCode.Conflict, archivo.StatusCode);
        Assert.Contains("EXPORTACION_FALLIDA", await archivo.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostSinCuerpo_ValidaAutorizacionAntesDe422_Y_FlujosE2ERegistroDecisionesYGlobal()
    {
        await using var factory = new AuditoriaApiFactory();
        using var cliente = factory.CreateClient();

        // Sugerencia 1: sin cuerpo -> 403 para rol no autorizado, 422 TIPO_EXPORTACION_INVALIDO para DIRECCION
        var sinCuerpoCoord = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "COORDINADOR"));
        Assert.Equal(HttpStatusCode.Forbidden, sinCuerpoCoord.StatusCode);

        var sinCuerpoDir = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sinCuerpoDir.StatusCode);
        Assert.Contains("TIPO_EXPORTACION_INVALIDO", await sinCuerpoDir.Content.ReadAsStringAsync());

        // Sugerencia 2a: REGISTRO_DECISIONES E2E con worker activo (CSV y JSON) en orden cronológico + inmutabilidad
        var reloj = new RelojSistemaCaracas();
        var proyectorAud = new ProyectorAuditoriaDecisiones(factory.Auditoria!, reloj);
        var proyectorEf = new ProyectorEstadoFinanciero(factory.Financiero!, reloj);
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var d1 = Guid.NewGuid();
        var d2 = Guid.NewGuid();
        var d3 = Guid.NewGuid();

        await proyectorAud.ProcesarEventoAsync(d3, "DecisionRegistradaV1",
            JsonSerializer.Serialize(new DecisionRegistradaV1(
                d3, "REVOCACION", "BECA", Guid.NewGuid().ToString("D"), p1, Guid.NewGuid(),
                Guid.NewGuid(), "COORDINADOR", false, T0.AddDays(3), "Tercera decisión", "Suspendida", "Revocada", "S4", null), Web));
        await proyectorAud.ProcesarEventoAsync(d1, "DecisionRegistradaV1",
            JsonSerializer.Serialize(new DecisionRegistradaV1(
                d1, "SUSPENSION", "BECA", Guid.NewGuid().ToString("D"), p1, Guid.NewGuid(),
                Guid.NewGuid(), "COORDINADOR", false, T0.AddDays(1), "Primera decisión", "Activa", "Suspendida", "S4", null), Web));
        await proyectorAud.ProcesarEventoAsync(d2, "DecisionRegistradaV1",
            JsonSerializer.Serialize(new DecisionRegistradaV1(
                d2, "INACTIVACION", "BECA", Guid.NewGuid().ToString("D"), p1, Guid.NewGuid(),
                null, "SISTEMA", true, T0.AddDays(2), "Segunda decisión", "Activa", "Inactiva", "S4", null), Web));

        var postDecJson = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "REGISTRO_DECISIONES", programaId = p1.ToString(), formato = "JSON" }));
        Assert.Equal(HttpStatusCode.Accepted, postDecJson.StatusCode);
        var expDecJsonId = (await postDecJson.Content.ReadFromJsonAsync<JsonElement>(Web)).GetProperty("exportacionId").GetGuid();
        await EsperarEstadoAsync(cliente, expDecJsonId, "LISTO");

        var archivoDecJson = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expDecJsonId}/archivo", "DIRECCION"));
        Assert.Equal(HttpStatusCode.OK, archivoDecJson.StatusCode);
        using (var doc = JsonDocument.Parse(await archivoDecJson.Content.ReadAsStringAsync()))
        {
            var items = doc.RootElement.GetProperty("decisiones");
            Assert.Equal(3, items.GetArrayLength());
            Assert.Equal(d1, items[0].GetProperty("registroDecisionId").GetGuid());
            Assert.Equal(d2, items[1].GetProperty("registroDecisionId").GetGuid());
            Assert.Equal("SISTEMA", items[1].GetProperty("actor").GetString());
            Assert.Equal(d3, items[2].GetProperty("registroDecisionId").GetGuid());
        }

        var postDecCsv = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "REGISTRO_DECISIONES", programaId = p1.ToString() }));
        Assert.Equal(HttpStatusCode.Accepted, postDecCsv.StatusCode);
        var expDecCsvId = (await postDecCsv.Content.ReadFromJsonAsync<JsonElement>(Web)).GetProperty("exportacionId").GetGuid();
        await EsperarEstadoAsync(cliente, expDecCsvId, "LISTO");
        var bytesCsv = await (await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expDecCsvId}/archivo", "DIRECCION"))).Content.ReadAsByteArrayAsync();
        Assert.Equal(0xEF, bytesCsv[0]);
        var textoCsv = Encoding.UTF8.GetString(bytesCsv, 3, bytesCsv.Length - 3);
        Assert.True(textoCsv.IndexOf("Primera decisión", StringComparison.Ordinal) < textoCsv.IndexOf("Segunda decisión", StringComparison.Ordinal));
        Assert.True(textoCsv.IndexOf("Segunda decisión", StringComparison.Ordinal) < textoCsv.IndexOf("Tercera decisión", StringComparison.Ordinal));

        // Inmutabilidad: las 3 decisiones siguen iguales tras exportar
        var trasExportar = await factory.Auditoria!.ConsultarDecisionesAsync(p1);
        Assert.Equal(3, trasExportar.Count);

        // Sugerencia 2b: USO_FONDOS global (programaId = null) con 2 programas (con y sin desembolsos)
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "AporteRegistrado.v1",
            JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "D", p1, "2026-2", 10_000m, "USD", T0), Web), T0);
        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(Guid.NewGuid(), p1, Guid.NewGuid(), Guid.NewGuid(), 1_000m, "USD", "BECARIO", new DateOnly(2026, 10, 5), "2026-2"), Web), T0);
        factory.Auditoria.RegistrarProgramaConocido(p1);

        await proyectorEf.ProcesarEventoAsync(Guid.NewGuid(), "AporteRegistrado.v1",
            JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "D", p2, "2026-2", 5_000m, "USD", T0), Web), T0);
        factory.Auditoria.RegistrarProgramaConocido(p2);

        var postGlobal = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/auditoria/exportaciones", "DIRECCION",
            cuerpo: new { tipo = "USO_FONDOS", formato = "JSON" }));
        Assert.Equal(HttpStatusCode.Accepted, postGlobal.StatusCode);
        var expGlobalId = (await postGlobal.Content.ReadFromJsonAsync<JsonElement>(Web)).GetProperty("exportacionId").GetGuid();
        await EsperarEstadoAsync(cliente, expGlobalId, "LISTO");

        var globalJson = await (await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
            HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{expGlobalId}/archivo", "DIRECCION"))).Content.ReadAsStringAsync();
        using var globalDoc = JsonDocument.Parse(globalJson);
        Assert.Equal(2, globalDoc.RootElement.GetProperty("programas").GetArrayLength());
        Assert.Contains("Sin desembolsos registrados", globalJson);
    }

    private static async Task<JsonElement> EsperarEstadoAsync(HttpClient cliente, Guid exportacionId, string esperado)
    {
        for (var i = 0; i < 40; i++)
        {
            var resp = await cliente.SendAsync(AuditoriaApiFactory.Solicitud(
                HttpMethod.Get, $"/api/v1/reportes/auditoria/exportaciones/{exportacionId}", "DIRECCION"));
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var json = await resp.Content.ReadFromJsonAsync<JsonElement>(Web);
            var estado = json.GetProperty("estado").GetString();
            if (string.Equals(estado, esperado, StringComparison.OrdinalIgnoreCase))
            {
                return json;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"La exportación {exportacionId} no alcanzó el estado {esperado}.");
    }

    private sealed class AuditoriaApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_rf36_{Guid.NewGuid():N}.db");
        private readonly bool _lecturaEnMemoria;
        private readonly bool _desactivarWorkerExportacion;

        public AuditoriaApiFactory(bool lecturaEnMemoria = true, bool desactivarWorkerExportacion = false)
        {
            _lecturaEnMemoria = lecturaEnMemoria;
            _desactivarWorkerExportacion = desactivarWorkerExportacion;
            SQLitePCL.Batteries_V2.Init();
        }

        public EstadoFinancieroEnMemoria? Financiero { get; private set; }
        public AuditoriaEnMemoria? Auditoria { get; private set; }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var connectionString = $"Data Source={_dbPath};Default Timeout=5";
                services.RemoveAll<DbContextOptions<ComunicacionesDbContext>>();
                services.RemoveAll<ComunicacionesDbContext>();
                services.AddDbContext<ComunicacionesDbContext>(options => options.UseSqlite(connectionString));

                if (_lecturaEnMemoria)
                {
                    Financiero = new EstadoFinancieroEnMemoria();
                    Auditoria = new AuditoriaEnMemoria(Financiero);

                    services.RemoveAll<IProyeccionEstadoFinanciero>();
                    services.RemoveAll<IRepositorioExportacionesFinancieras>();
                    services.RemoveAll<IConsultaEstadoFinanciero>();
                    services.RemoveAll<IAlmacenamientoExportacionFinanciera>();
                    services.RemoveAll<IEscritorProyeccionEstadoFinanciero>();

                    services.AddSingleton(Financiero);
                    services.AddSingleton<IProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                    services.AddSingleton<IRepositorioExportacionesFinancieras>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                    services.AddSingleton<IConsultaEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                    services.AddSingleton<IAlmacenamientoExportacionFinanciera>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                    services.AddSingleton<IEscritorProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());

                    services.RemoveAll<IConsultaAuditoriaDecisiones>();
                    services.RemoveAll<IProyeccionAuditoriaFondos>();
                    services.RemoveAll<IRepositorioExportacionesAuditoria>();
                    services.RemoveAll<IAlmacenamientoExportacionAuditoria>();
                    services.RemoveAll<IEscritorProyeccionAuditoria>();

                    services.AddSingleton(Auditoria);
                    services.AddSingleton<IConsultaAuditoriaDecisiones>(sp => sp.GetRequiredService<AuditoriaEnMemoria>());
                    services.AddSingleton<IProyeccionAuditoriaFondos>(sp => sp.GetRequiredService<AuditoriaEnMemoria>());
                    services.AddSingleton<IRepositorioExportacionesAuditoria>(sp => sp.GetRequiredService<AuditoriaEnMemoria>());
                    services.AddSingleton<IAlmacenamientoExportacionAuditoria>(sp => sp.GetRequiredService<AuditoriaEnMemoria>());
                    services.AddSingleton<IEscritorProyeccionAuditoria>(sp => sp.GetRequiredService<AuditoriaEnMemoria>());
                }

                if (_desactivarWorkerExportacion)
                {
                    var worker = services.FirstOrDefault(d =>
                        d.ImplementationType?.Name == "ProcesadorExportacionesAuditoriaWorker");
                    if (worker is not null)
                    {
                        services.Remove(worker);
                    }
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
            object? cuerpo = null)
        {
            var req = new HttpRequestMessage(metodo, ruta);
            if (rol is not null)
            {
                req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
                req.Headers.Add("X-Actor-Rol", rol);
            }

            if (cuerpo is not null)
            {
                req.Content = JsonContent.Create(cuerpo);
            }

            return req;
        }
    }
}
