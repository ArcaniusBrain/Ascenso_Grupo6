using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>
/// Pruebas de punta a punta de RF-24 sobre la API de S5 (SQLite, reloj fijo). Cada prueba nombra el escenario de
/// specs/seguimiento-academico/spec.md que verifica.
/// </summary>
public sealed class ReportesAcademicosApiTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly RelojFijo _reloj = new(Datos.Caracas(2027, 2, 15, 10));
    private BaseDatosPrueba _bd = null!;
    private WebApplicationFactory<Program> _factory = null!;

    public async Task InitializeAsync()
    {
        _bd = await BaseDatosPrueba.CrearAsync();
        await using (var db = _bd.CrearContexto())
        {
            await Datos.SembrarAsync(db);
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

    // ── Actores ───────────────────────────────────────────────────────────────

    private HttpClient Cliente(Guid usuario, string rol, Guid? programa = null, Guid? universidad = null)
    {
        var cliente = _factory.CreateClient();
        cliente.DefaultRequestHeaders.Add("X-Actor-Usuario-Id", usuario.ToString());
        cliente.DefaultRequestHeaders.Add("X-Actor-Rol", rol);
        if (programa is not null)
        {
            cliente.DefaultRequestHeaders.Add("X-Actor-Programas", programa.ToString());
        }

        if (universidad is not null)
        {
            cliente.DefaultRequestHeaders.Add("X-Actor-Universidad-Id", universidad.ToString());
        }

        return cliente;
    }

    private HttpClient Pedro() => Cliente(Datos.UsuarioPedro, "BECARIO");
    private HttpClient Coordinador() => Cliente(Datos.Coordinador, "COORDINADOR", Datos.BecasIngenieria);
    private HttpClient EnlaceNorte(Guid? usuario = null) => Cliente(usuario ?? Datos.EnlaceNorteA, "ENLACE_UNIVERSIDAD", universidad: Datos.UniversidadNorte);

    private async Task RegistrarPlazo20FebAsync()
    {
        var respuesta = await Coordinador().PostAsJsonAsync(
            "/api/v1/seguimiento/plazos-reporte",
            new { programaId = Datos.BecasIngenieria, codigoPeriodo = "2026-2", fechaLimite = "2027-02-20" });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
    }

    private static object ReporteCompleto(Guid becaId, string? estadoMatricula = "Inscrito", int? reprobadas = 0) => new
    {
        becaId,
        codigoPeriodo = "2026-2",
        promedio = 16.5m,
        materiasAprobadas = 6,
        materiasReprobadas = reprobadas,
        estadoMatricula
    };

    private static async Task<JsonElement> LeerJson(HttpResponseMessage respuesta) =>
        JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement;

    private async Task<IReadOnlyList<string>> AlertasAsync()
    {
        var alertas = await LeerJson(await Coordinador().GetAsync("/api/v1/seguimiento/alertas-entrega-tardia"));
        return alertas.EnumerateArray().Select(a => a.GetProperty("mensaje").GetString()!).ToList();
    }

    // ── HU-24.1 ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU24_1_E1_EntregaCompletaATiempo()
    {
        await RegistrarPlazo20FebAsync();
        _reloj.Ahora = Datos.Caracas(2027, 2, 15, 10);

        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaPedro));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuerpo = await LeerJson(respuesta);
        Assert.False(cuerpo.GetProperty("tardio").GetBoolean());
        Assert.Equal("2026-2", cuerpo.GetProperty("codigoPeriodo").GetString());
        Assert.Empty(await AlertasAsync());

        await using var db = _bd.CrearContexto();
        var outbox = await db.OutboxMessages.AsNoTracking().ToListAsync();
        var mensaje = Assert.Single(outbox, m => m.EventType == "ReporteAcademicoRegistrado.v1");
        var payload = JsonDocument.Parse(mensaje.PayloadJson).RootElement.GetProperty("payload");
        Assert.False(payload.GetProperty("tardio").GetBoolean());
        Assert.Equal("BECARIO", payload.GetProperty("origenReporte").GetString());
        Assert.Contains(outbox, m => m.EventType.StartsWith("DecisionRegistrada", StringComparison.Ordinal));
        var decision = await db.RegistrosDecision.AsNoTracking().SingleAsync();
        Assert.Equal(TipoDecision.REPORTE_ACADEMICO, decision.Tipo);
    }

    [Fact]
    public async Task HU24_1_E2_FaltaUnDato()
    {
        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaPedro, estadoMatricula: null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal(
            "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.",
            (await LeerJson(respuesta)).GetProperty("detail").GetString());

        await using var db = _bd.CrearContexto();
        Assert.Empty(await db.ReportesAcademicos.ToListAsync());
    }

    [Fact]
    public async Task HU24_1_E3_EntregaTardia()
    {
        await RegistrarPlazo20FebAsync();
        _reloj.Ahora = Datos.Caracas(2027, 2, 25, 9);

        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaPedro));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.True((await LeerJson(respuesta)).GetProperty("tardio").GetBoolean());
        Assert.Equal(["Reporte académico de Pedro Gómez entregado tarde (2026-2)"], await AlertasAsync());

        await using var db = _bd.CrearContexto();
        var mensaje = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.EventType == "ReporteAcademicoRegistrado.v1");
        Assert.True(JsonDocument.Parse(mensaje.PayloadJson).RootElement.GetProperty("payload").GetProperty("tardio").GetBoolean());
    }

    [Fact]
    public async Task HU24_1_E4_SoloSuPropiaBeca()
    {
        var becas = await LeerJson(await Pedro().GetAsync("/api/v1/seguimiento/mis-becas"));
        Assert.Equal([Datos.BecaPedro], becas.EnumerateArray().Select(b => b.GetProperty("becaId").GetGuid()));

        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaLucia));
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);

        var ajenos = await Pedro().GetAsync($"/api/v1/reportes-academicos?becaId={Datos.BecaLucia}");
        Assert.Equal(HttpStatusCode.NotFound, ajenos.StatusCode);
    }

    [Fact]
    public async Task HU24_1_E5_EntregaEnLaUltimaHoraDeLaFechaLimite()
    {
        await RegistrarPlazo20FebAsync();
        _reloj.Ahora = Datos.Caracas(2027, 2, 20, 23, 59);

        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaPedro));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.False((await LeerJson(respuesta)).GetProperty("tardio").GetBoolean());
        Assert.Empty(await AlertasAsync());
    }

    [Fact]
    public async Task HU24_1_E6_PeriodoNoRegistrado()
    {
        var periodos = await LeerJson(await Pedro().GetAsync("/api/v1/seguimiento/periodos"));
        Assert.DoesNotContain("2027-1", periodos.EnumerateArray().Select(p => p.GetString()));

        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", new
        {
            becaId = Datos.BecaPedro, codigoPeriodo = "2027-1", promedio = 16.5m, materiasAprobadas = 6, materiasReprobadas = 0, estadoMatricula = "Inscrito"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal("PERIODO_NO_REGISTRADO", (await LeerJson(respuesta)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task HU24_1_E7_RegistroDeLaFechaLimitePorElCoordinador()
    {
        await RegistrarPlazo20FebAsync();

        var consulta = await Coordinador().GetAsync($"/api/v1/seguimiento/plazos-reporte?programaId={Datos.BecasIngenieria}&codigoPeriodo=2026-2");
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        Assert.Equal("2027-02-20", (await LeerJson(consulta)).GetProperty("fechaLimite").GetString());

        var duplicado = await Coordinador().PostAsJsonAsync(
            "/api/v1/seguimiento/plazos-reporte",
            new { programaId = Datos.BecasIngenieria, codigoPeriodo = "2026-2", fechaLimite = "2027-02-28" });
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);

        var otroCoordinador = Cliente(Datos.Coordinador, "COORDINADOR", Datos.BecasArte);
        var ajeno = await otroCoordinador.PostAsJsonAsync(
            "/api/v1/seguimiento/plazos-reporte",
            new { programaId = Datos.BecasIngenieria, codigoPeriodo = "2026-1", fechaLimite = "2026-08-20" });
        Assert.Equal(HttpStatusCode.Forbidden, ajeno.StatusCode);
    }

    [Fact]
    public async Task HU24_1_E8_EntregaPasadaLaMedianocheDelDiaLimite()
    {
        await RegistrarPlazo20FebAsync();
        _reloj.Ahora = Datos.Caracas(2027, 2, 21, 0, 5);

        var respuesta = await Pedro().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaPedro));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.True((await LeerJson(respuesta)).GetProperty("tardio").GetBoolean());
        Assert.Single(await AlertasAsync());
    }

    // ── HU-24.2 ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU24_2_E1_RegistroDesdeLaUniversidad()
    {
        var respuesta = await EnlaceNorte().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaLucia));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal("ENLACE_UNIVERSIDAD", (await LeerJson(respuesta)).GetProperty("origen").GetString());

        var reportes = await LeerJson(await EnlaceNorte().GetAsync($"/api/v1/reportes-academicos?becaId={Datos.BecaLucia}"));
        var reporte = Assert.Single(reportes.EnumerateArray());
        Assert.Equal("2026-2", reporte.GetProperty("codigoPeriodo").GetString());
        Assert.Equal("Universidad del Norte", reporte.GetProperty("origenDescripcion").GetString());
        Assert.Equal(Datos.EnlaceNorteA, reporte.GetProperty("autorId").GetGuid());
    }

    [Fact]
    public async Task HU24_2_E3_BecarioDeOtraUniversidad()
    {
        var becarios = await LeerJson(await EnlaceNorte().GetAsync("/api/v1/seguimiento/universidad/becarios"));
        var ids = becarios.EnumerateArray().Select(b => b.GetProperty("becaId").GetGuid()).ToList();
        Assert.DoesNotContain(Datos.BecaPedro, ids);
        Assert.Contains(Datos.BecaLucia, ids);

        var respuesta = await EnlaceNorte().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaPedro));
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task HU24_2_E4_RegistroTardioDesdeLaUniversidad()
    {
        await RegistrarPlazo20FebAsync();
        _reloj.Ahora = Datos.Caracas(2027, 2, 22, 10);

        var respuesta = await EnlaceNorte().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaLucia));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.True((await LeerJson(respuesta)).GetProperty("tardio").GetBoolean());
        Assert.Equal(["Reporte académico de Lucía Pérez entregado tarde (2026-2)"], await AlertasAsync());
    }

    [Fact]
    public async Task HU24_2_E5_AislamientoEntreEnlacesDeLaMismaUniversidad()
    {
        var registro = await EnlaceNorte().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaLucia));
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        var reporteId = (await LeerJson(registro)).GetProperty("reporteId").GetGuid();

        var enlaceB = EnlaceNorte(Datos.EnlaceNorteB);
        var modificar = await enlaceB.PutAsJsonAsync($"/api/v1/reportes-academicos/{reporteId}", ReporteCompleto(Datos.BecaLucia));
        var eliminar = await enlaceB.DeleteAsync($"/api/v1/reportes-academicos/{reporteId}");
        var parche = await enlaceB.PatchAsJsonAsync($"/api/v1/reportes-academicos/{reporteId}", new { promedio = 20 });

        Assert.Contains(modificar.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Contains(eliminar.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Contains(parche.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });

        var reportes = await LeerJson(await enlaceB.GetAsync($"/api/v1/reportes-academicos?becaId={Datos.BecaLucia}"));
        Assert.Equal(Datos.EnlaceNorteA, Assert.Single(reportes.EnumerateArray()).GetProperty("autorId").GetGuid());
    }

    [Fact]
    public async Task HU24_2_E6_DatosIncompletosDesdeLaUniversidad()
    {
        var respuesta = await EnlaceNorte().PostAsJsonAsync("/api/v1/reportes-academicos", ReporteCompleto(Datos.BecaLucia, reprobadas: null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Equal(
            "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.",
            (await LeerJson(respuesta)).GetProperty("detail").GetString());
    }

    // ── Borde HTTP (tarea 6.1) ───────────────────────────────────────────────

    [Fact]
    public async Task SinCabecerasDeActor_NoAutenticado_YConCabeceras_Responde()
    {
        var anonimo = await _factory.CreateClient().GetAsync("/api/v1/seguimiento/periodos");
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);

        var autenticado = await Pedro().GetAsync("/api/v1/seguimiento/periodos");
        Assert.Equal(HttpStatusCode.OK, autenticado.StatusCode);
    }

    [Fact]
    public async Task EnlaceSinUniversidad_Prohibido()
    {
        var enlaceSinUniversidad = Cliente(Datos.EnlaceNorteA, "ENLACE_UNIVERSIDAD");

        var respuesta = await enlaceSinUniversidad.GetAsync("/api/v1/seguimiento/universidad/becarios");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }
}
