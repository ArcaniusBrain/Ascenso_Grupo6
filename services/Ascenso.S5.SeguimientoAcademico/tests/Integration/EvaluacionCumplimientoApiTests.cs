using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>
/// Pruebas de punta a punta de la evaluación de cumplimiento (RF-25, HU-25.1) sobre la API de S5 (SQLite, reloj
/// fijo). Cada prueba nombra el escenario de specs/seguimiento-academico/spec.md que verifica.
/// </summary>
public sealed class EvaluacionCumplimientoApiTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid BecasSalud = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");
    private static readonly Guid UsuarioCarla = Guid.Parse("cccccccc-0000-0000-0000-0000000000c2");
    private const string RutaPendientes = "/api/v1/seguimiento/evaluaciones-cumplimiento/pendientes";

    private readonly RelojFijo _reloj = new(Datos.Caracas(2027, 3, 1, 9));
    private BaseDatosPrueba _bd = null!;
    private WebApplicationFactory<Program> _factory = null!;

    public async Task InitializeAsync()
    {
        _bd = await BaseDatosPrueba.CrearAsync();
        await using (var db = _bd.CrearContexto())
        {
            await Datos.SembrarAsync(db);
            await SembrarCondicionesAsync(db, Datos.BecasIngenieria, "");
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<SeguimientoDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SeguimientoDbContext>>();
                services.AddDbContext<SeguimientoDbContext>(options => _bd.ConfigurarOpciones(options));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
            });
        });
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _bd.DisposeAsync();
    }

    private static async Task SembrarCondicionesAsync(SeguimientoDbContext db, Guid programaId, string reportesExigidos)
    {
        var existente = await db.ReferenciasCondicionesPrograma.FirstOrDefaultAsync(c => c.ProgramaId == programaId);
        if (existente is not null)
        {
            db.ReferenciasCondicionesPrograma.Remove(existente);
            await db.SaveChangesAsync();
        }

        db.ReferenciasCondicionesPrograma.Add(new ReferenciaCondicionesPrograma
        {
            ProgramaId = programaId,
            PromedioMinimo = 14m,
            ExigeHorasServicio = false,
            ReportesExigidos = reportesExigidos,
            ActualizadoEnUtc = DateTimeOffset.UnixEpoch
        });
        await db.SaveChangesAsync();
    }

    // ── Actores ───────────────────────────────────────────────────────────────

    private HttpClient Cliente(Guid usuario, string rol, Guid? programa = null)
    {
        var cliente = _factory.CreateClient();
        cliente.DefaultRequestHeaders.Add("X-Actor-Usuario-Id", usuario.ToString());
        cliente.DefaultRequestHeaders.Add("X-Actor-Rol", rol);
        if (programa is not null)
        {
            cliente.DefaultRequestHeaders.Add("X-Actor-Programas", programa.ToString());
        }

        return cliente;
    }

    private HttpClient Coordinador() => Cliente(Datos.Coordinador, "COORDINADOR", Datos.BecasIngenieria);
    private HttpClient Carla() => Cliente(UsuarioCarla, "COORDINADOR", BecasSalud);

    // ── Datos ─────────────────────────────────────────────────────────────────

    /// <summary>Reporte entregado por el propio becario por la API pública (HU-24.1).</summary>
    private async Task<Guid> EntregarReporteAsync(Guid usuario, Guid becaId, decimal promedio)
    {
        var respuesta = await Cliente(usuario, "BECARIO").PostAsJsonAsync("/api/v1/reportes-academicos", new
        {
            becaId,
            codigoPeriodo = "2026-2",
            promedio,
            materiasAprobadas = 6,
            materiasReprobadas = 0,
            estadoMatricula = "Inscrito"
        });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await LeerJson(respuesta)).GetProperty("reporteId").GetGuid();
    }

    /// <summary>Reporte recibido por API de la universidad (HU-24.3), guardado directamente: esa vía aún no tiene ruta.</summary>
    private async Task<Guid> GuardarReporteApiAsync(Guid becaId, decimal promedio)
    {
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(), becaId, new CodigoPeriodo("2026-2"), promedio, 5, 1, "Inscrito",
            OrigenReporte.API_UNIVERSIDAD, Datos.UniversidadNorte, Guid.NewGuid(), null,
            Datos.Caracas(2027, 2, 18, 8), new ClasificadorEstadoMatricula());

        await using var db = _bd.CrearContexto();
        db.ReportesAcademicos.Add(reporte);
        await db.SaveChangesAsync();
        return reporte.Id;
    }

    private static object Marcas(params (string Condicion, bool? Cumple)[] marcas) =>
        new { resultados = marcas.Select(m => new { condicion = m.Condicion, cumple = m.Cumple }).ToArray() };

    private static string RutaEvaluacion(Guid reporteId) => $"/api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento";

    private static async Task<JsonElement> LeerJson(HttpResponseMessage respuesta) =>
        JsonSerializer.Deserialize<JsonElement>(await respuesta.Content.ReadAsStringAsync(), Json);

    // ── Escenarios ────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU25_1_E6_SinReportesPendientes()
    {
        var respuesta = await Coordinador().GetAsync($"{RutaPendientes}?programaId={Datos.BecasIngenieria}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await LeerJson(respuesta);
        Assert.Equal(0, json.GetProperty("items").GetArrayLength());
        Assert.Equal("No hay reportes académicos pendientes de evaluar.", json.GetProperty("mensaje").GetString());
    }

    [Fact]
    public async Task HU25_1_E3_BecarioQueCumple()
    {
        var reporteId = await EntregarReporteAsync(Datos.UsuarioPedro, Datos.BecaPedro, 16.5m);

        var detalle = await LeerJson(await Coordinador().GetAsync(RutaEvaluacion(reporteId)));
        Assert.Equal(16.5m, detalle.GetProperty("reporte").GetProperty("promedio").GetDecimal());
        Assert.Equal("Promedio mínimo 14", detalle.GetProperty("condiciones")[0].GetString());

        var respuesta = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", true)));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var json = await LeerJson(respuesta);
        Assert.Equal("CUMPLE", json.GetProperty("resultado").GetString());
        Assert.Equal(0, json.GetProperty("condicionesIncumplidas").GetArrayLength());

        await using var db = _bd.CrearContexto();
        Assert.False(await db.OutboxMessages.AnyAsync(m => m.EventType == "IncumplimientoDetectado.v1"));
        Assert.True(await db.RegistrosDecision.AnyAsync(r => r.Tipo == TipoDecision.CUMPLIMIENTO_EVALUADO));

        // RF-26 / HU-26.2: el resultado favorable también sale para S4.
        var evaluado = await db.OutboxMessages.SingleAsync(m => m.EventType == "CumplimientoEvaluado.v1");
        var payloadEvaluado = JsonSerializer.Deserialize<JsonElement>(evaluado.PayloadJson, Json).GetProperty("payload");
        Assert.Equal("CUMPLE", payloadEvaluado.GetProperty("resultado").GetString());
        Assert.Equal(Datos.BecaPedro, payloadEvaluado.GetProperty("becaId").GetGuid());
    }

    [Fact]
    public async Task HU25_1_E4_BecarioQueNoCumple_QuedaPendienteDeConsecuencia()
    {
        var reporteId = await EntregarReporteAsync(Datos.UsuarioLucia, Datos.BecaLucia, 12m);

        var respuesta = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", false)));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var json = await LeerJson(respuesta);
        Assert.Equal("NO_CUMPLE", json.GetProperty("resultado").GetString());
        Assert.Equal("Promedio mínimo 14", json.GetProperty("condicionesIncumplidas")[0].GetString());

        await using var db = _bd.CrearContexto();
        var evaluadoNoCumple = await db.OutboxMessages.SingleAsync(m => m.EventType == "CumplimientoEvaluado.v1");
        Assert.Equal("NO_CUMPLE", JsonSerializer.Deserialize<JsonElement>(evaluadoNoCumple.PayloadJson, Json).GetProperty("payload").GetProperty("resultado").GetString());
        var mensaje = await db.OutboxMessages.SingleAsync(m => m.EventType == "IncumplimientoDetectado.v1");
        var payload = JsonSerializer.Deserialize<JsonElement>(mensaje.PayloadJson, Json).GetProperty("payload");
        Assert.Equal(reporteId, payload.GetProperty("reporteId").GetGuid());
        Assert.Equal(Datos.BecaLucia, payload.GetProperty("becaId").GetGuid());
        Assert.Equal("Promedio mínimo 14", payload.GetProperty("condicionesIncumplidas")[0].GetString());
    }

    [Fact]
    public async Task HU25_1_E5_EvaluacionIncompleta()
    {
        await using (var db = _bd.CrearContexto())
        {
            await SembrarCondicionesAsync(db, Datos.BecasIngenieria, "Entrega del reporte académico");
        }

        var reporteId = await EntregarReporteAsync(Datos.UsuarioLucia, Datos.BecaLucia, 12m);

        var respuesta = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", false)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Contains("Indica si se cumple cada condición de permanencia.", await respuesta.Content.ReadAsStringAsync());
        await using var verificacion = _bd.CrearContexto();
        Assert.False(await verificacion.EvaluacionesCumplimiento.AnyAsync());
    }

    [Fact]
    public async Task HU25_1_E8_EvaluacionConcurrenteDelMismoReporte()
    {
        var reporteId = await EntregarReporteAsync(Datos.UsuarioPedro, Datos.BecaPedro, 16.5m);

        var primera = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", true)));
        var segunda = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", false)));

        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Contains("EVALUACION_YA_REGISTRADA", await segunda.Content.ReadAsStringAsync());

        await using var db = _bd.CrearContexto();
        var unica = await db.EvaluacionesCumplimiento.AsNoTracking().SingleAsync(e => e.ReporteId == reporteId);
        Assert.Equal(ResultadoGlobal.CUMPLE, unica.Resultado);
    }

    [Fact]
    public async Task HU25_1_E10_EvaluacionesPendientesDeUnProgramaAjeno()
    {
        var reporteId = await EntregarReporteAsync(Datos.UsuarioLucia, Datos.BecaLucia, 12m);

        var lista = await Carla().GetAsync($"{RutaPendientes}?programaId={Datos.BecasIngenieria}");
        Assert.Equal(HttpStatusCode.Forbidden, lista.StatusCode);

        var propios = await LeerJson(await Carla().GetAsync(RutaPendientes));
        Assert.Equal(0, propios.GetProperty("items").GetArrayLength());

        var detalle = await Carla().GetAsync(RutaEvaluacion(reporteId));
        Assert.Equal(HttpStatusCode.NotFound, detalle.StatusCode);
        Assert.DoesNotContain("Promedio mínimo", await detalle.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HU25_1_EvaluarUnReporteDeUnProgramaAjeno()
    {
        var reporteId = await EntregarReporteAsync(Datos.UsuarioLucia, Datos.BecaLucia, 12m);

        var respuesta = await Carla().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", false)));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        await using var db = _bd.CrearContexto();
        Assert.False(await db.EvaluacionesCumplimiento.AnyAsync());
    }

    [Fact]
    public async Task HU25_1_E11_EvaluacionDeUnReporteRecibidoPorApi()
    {
        var reporteId = await GuardarReporteApiAsync(Datos.BecaLucia, 12m);

        var pendientes = await LeerJson(await Coordinador().GetAsync(RutaPendientes));
        var item = Assert.Single(pendientes.GetProperty("items").EnumerateArray());
        Assert.Equal(reporteId, item.GetProperty("reporteId").GetGuid());
        Assert.Equal("API_UNIVERSIDAD", item.GetProperty("origen").GetString());

        var respuesta = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", false)));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    [Fact]
    public async Task HU25_1_ElReporteEvaluadoSaleDeLaListaDePendientes()
    {
        var reportePedro = await EntregarReporteAsync(Datos.UsuarioPedro, Datos.BecaPedro, 16.5m);
        var reporteLucia = await EntregarReporteAsync(Datos.UsuarioLucia, Datos.BecaLucia, 12m);

        var antes = await LeerJson(await Coordinador().GetAsync($"{RutaPendientes}?codigoPeriodo=2026-2"));
        Assert.Equal(2, antes.GetProperty("items").GetArrayLength());

        Assert.Equal(HttpStatusCode.Created,
            (await Coordinador().PostAsJsonAsync(RutaEvaluacion(reportePedro), Marcas(("Promedio mínimo 14", true)))).StatusCode);

        var despues = await LeerJson(await Coordinador().GetAsync($"{RutaPendientes}?codigoPeriodo=2026-2"));
        var restante = Assert.Single(despues.GetProperty("items").EnumerateArray());
        Assert.Equal(reporteLucia, restante.GetProperty("reporteId").GetGuid());
        Assert.Equal("Lucía Pérez", restante.GetProperty("nombreBecario").GetString());

        var detallePedro = await LeerJson(await Coordinador().GetAsync(RutaEvaluacion(reportePedro)));
        Assert.Equal("CUMPLE", detallePedro.GetProperty("evaluacion").GetProperty("resultado").GetString());
    }

    // ── HU-25.2: lo que ve el becario ────────────────────────────────────────

    private const string RutaMisEvaluaciones = "/api/v1/seguimiento/mis-evaluaciones-permanencia";

    /// <summary>Evalúa un reporte por la API y devuelve el id de la evaluación (HU-25.1).</summary>
    private async Task<Guid> EvaluarAsync(Guid usuario, Guid becaId, bool cumple)
    {
        var reporteId = await EntregarReporteAsync(usuario, becaId, cumple ? 16.5m : 12m);
        var respuesta = await Coordinador().PostAsJsonAsync(RutaEvaluacion(reporteId), Marcas(("Promedio mínimo 14", cumple)));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await LeerJson(respuesta)).GetProperty("evaluacionId").GetGuid();
    }

    /// <summary>Simula la llegada de ConsecuenciaPermanenciaAplicada.v1 desde S4 (design.md §7).</summary>
    private async Task AplicarConsecuenciaEnS4Async(Guid evaluacionId, Guid becaId, string consecuencia, string siguientePaso)
    {
        var payload = new ConsecuenciaPermanenciaAplicadaV1(
            evaluacionId, becaId, "2026-2", ["Promedio mínimo 14"], consecuencia, siguientePaso, Datos.Caracas(2027, 3, 2, 9));

        await using var db = _bd.CrearContexto();
        var resultado = await new ProyectorReferenciasSeguimiento(db, _reloj).ProcesarEventoAsync(
            Guid.NewGuid(), ProyectorReferenciasSeguimiento.EventoConsecuenciaAplicada, JsonSerializer.Serialize(payload, Json));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
    }

    [Fact]
    public async Task HU25_2_E4_LuciaVeLaCondicionElPeriodoLaSuspensionYElSiguientePaso()
    {
        var evaluacionId = await EvaluarAsync(Datos.UsuarioLucia, Datos.BecaLucia, cumple: false);
        await AplicarConsecuenciaEnS4Async(evaluacionId, Datos.BecaLucia, "SUSPENSION", "Presentar plan de recuperación académica");

        var respuesta = await Cliente(Datos.UsuarioLucia, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaLucia}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("justificacion", texto, StringComparison.OrdinalIgnoreCase);
        var item = Assert.Single(JsonSerializer.Deserialize<JsonElement>(texto, Json).EnumerateArray());
        Assert.Equal("NO_CUMPLE", item.GetProperty("resultado").GetString());
        Assert.Equal("Promedio mínimo 14", Assert.Single(item.GetProperty("condicionesIncumplidas").EnumerateArray()).GetString());
        Assert.Equal("2026-2", item.GetProperty("codigoPeriodo").GetString());
        Assert.Equal("SUSPENSION", item.GetProperty("consecuencia").GetString());
        Assert.Equal("Presentar plan de recuperación académica", item.GetProperty("siguientePaso").GetString());
    }

    [Fact]
    public async Task HU25_2_E5_PedroVeQueCumple()
    {
        await EvaluarAsync(Datos.UsuarioPedro, Datos.BecaPedro, cumple: true);

        var respuesta = await Cliente(Datos.UsuarioPedro, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaPedro}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var item = Assert.Single((await LeerJson(respuesta)).EnumerateArray());
        Assert.Equal("CUMPLE", item.GetProperty("resultado").GetString());
        Assert.Equal(0, item.GetProperty("condicionesIncumplidas").GetArrayLength());
        Assert.Equal("Cumples las condiciones de permanencia del periodo 2026-2.", item.GetProperty("mensaje").GetString());
    }

    [Fact]
    public async Task HU25_2_E4_E5_ElBecarioRecibeElResultadoDeCadaCondicion()
    {
        await EvaluarAsync(Datos.UsuarioPedro, Datos.BecaPedro, cumple: true);
        var evaluacionLucia = await EvaluarAsync(Datos.UsuarioLucia, Datos.BecaLucia, cumple: false);
        await AplicarConsecuenciaEnS4Async(evaluacionLucia, Datos.BecaLucia, "SUSPENSION", "Presentar plan de recuperación académica");

        var pedro = Assert.Single((await LeerJson(
            await Cliente(Datos.UsuarioPedro, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaPedro}"))).EnumerateArray());
        var lucia = Assert.Single((await LeerJson(
            await Cliente(Datos.UsuarioLucia, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaLucia}"))).EnumerateArray());

        var condicionPedro = Assert.Single(pedro.GetProperty("resultados").EnumerateArray());
        Assert.Equal("Promedio mínimo 14", condicionPedro.GetProperty("condicion").GetString());
        Assert.True(condicionPedro.GetProperty("cumple").GetBoolean());
        var condicionLucia = Assert.Single(lucia.GetProperty("resultados").EnumerateArray());
        Assert.Equal("Promedio mínimo 14", condicionLucia.GetProperty("condicion").GetString());
        Assert.False(condicionLucia.GetProperty("cumple").GetBoolean());

        // Un becario ajeno sigue sin ver la beca, ni sus resultados (E6).
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await Cliente(Datos.UsuarioPedro, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaLucia}")).StatusCode);
    }

    [Fact]
    public async Task HU25_2_E6_PedroNoVeLaBecaDeLucia()
    {
        var evaluacionId = await EvaluarAsync(Datos.UsuarioLucia, Datos.BecaLucia, cumple: false);
        await AplicarConsecuenciaEnS4Async(evaluacionId, Datos.BecaLucia, "SUSPENSION", "Presentar plan de recuperación académica");

        var respuesta = await Cliente(Datos.UsuarioPedro, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaLucia}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task HU25_2_E9_BecaRevocada_IndicaQueNoPuedeReactivarse()
    {
        var evaluacionId = await EvaluarAsync(Datos.UsuarioLucia, Datos.BecaLucia, cumple: false);
        await AplicarConsecuenciaEnS4Async(evaluacionId, Datos.BecaLucia, "REVOCACION", "Postular de nuevo en el próximo ciclo");

        var respuesta = await Cliente(Datos.UsuarioLucia, "BECARIO").GetAsync($"{RutaMisEvaluaciones}?becaId={Datos.BecaLucia}");

        var item = Assert.Single((await LeerJson(respuesta)).EnumerateArray());
        Assert.Equal("REVOCACION", item.GetProperty("consecuencia").GetString());
        Assert.Equal(
            "Tu beca no puede reactivarse. Para continuar, debes postular de nuevo.",
            item.GetProperty("mensaje").GetString());
    }
}
