using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Api.Seguridad;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>
/// HU-24.3 de punta a punta: token firmado → API de S5 → Outbox → proceso en segundo plano → resultado. Cada prueba nombra
/// el escenario de specs/seguimiento-academico/spec.md que verifica.
/// </summary>
public sealed class LotesReportesApiTests : IAsyncLifetime
{
    private const string Emisor = "https://keycloak.prueba/realms/ascenso";
    private const string Audiencia = "ascenso-api";
    private const string CodigoLucia = "N-1001";
    private static readonly Guid CuentaNorte = Guid.Parse("eeeeeeee-0000-0000-0000-000000000001");
    private static readonly RsaSecurityKey Clave = new(RSA.Create(2048)) { KeyId = "keycloak" };

    private readonly RelojFijo _reloj = new(Datos.Caracas(2027, 2, 15, 10));
    private BaseDatosPrueba _bd = null!;
    private WebApplicationFactory<Program> _factory = null!;

    public async Task InitializeAsync()
    {
        _bd = await BaseDatosPrueba.CrearAsync();
        await using (var db = _bd.CrearContexto())
        {
            await Datos.SembrarAsync(db);
            (await db.ReferenciasUniversidades.SingleAsync(u => u.UniversidadId == Datos.UniversidadNorte)).ViaDatosAcademicos = "API";
            (await db.ReferenciasUniversidades.SingleAsync(u => u.UniversidadId == Datos.UniversidadSur)).ViaDatosAcademicos = "MANUAL";
            await db.SaveChangesAsync();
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

                // Solo se sustituye de dónde salen las claves: las demás comprobaciones son las de producción.
                services.PostConfigure<JwtBearerOptions>(AutenticacionUniversidadApi.Esquema, o =>
                {
                    o.TokenValidationParameters.ValidIssuer = Emisor;
                    o.TokenValidationParameters.IssuerSigningKey = Clave;
                });
            });
        });

        await AsignarCodigoLuciaAsync();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _bd.DisposeAsync();
    }

    // ── Ayudas ───────────────────────────────────────────────────────────────

    private static string Token(
        Guid? universidad,
        string permiso = AutenticacionUniversidadApi.Permiso,
        string emisor = Emisor,
        string audiencia = Audiencia,
        SecurityKey? clave = null,
        TimeSpan? vence = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = CuentaNorte.ToString(), ["scope"] = $"profile {permiso}" };
        if (universidad is not null)
        {
            claims["universidad_id"] = universidad.ToString()!;
        }

        var expira = DateTime.UtcNow + (vence ?? TimeSpan.FromMinutes(5));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor,
            Audience = audiencia,
            Claims = claims,
            NotBefore = expira.AddHours(-1),
            IssuedAt = expira.AddHours(-1),
            Expires = expira,
            SigningCredentials = new SigningCredentials(clave ?? Clave, SecurityAlgorithms.RsaSha256)
        });
    }

    private HttpClient ClienteApi(string? token)
    {
        var cliente = _factory.CreateClient();
        if (token is not null)
        {
            cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return cliente;
    }

    private HttpClient Norte() => ClienteApi(Token(Datos.UniversidadNorte));

    private HttpClient Interno(Guid usuario, string rol, Guid? programa = null, Guid? universidad = null)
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

    private HttpClient Coordinador() => Interno(Datos.Coordinador, "COORDINADOR", Datos.BecasIngenieria);
    private HttpClient EnlaceNorte() => Interno(Datos.EnlaceNorteA, "ENLACE_UNIVERSIDAD", universidad: Datos.UniversidadNorte);

    private static string Ruta(Guid universidad) => $"/api/v1/universidades/{universidad}/reportes-academicos";

    private static object Reporte(string codigo = CodigoLucia, int? reprobadas = 0, string matricula = "Inscrito") => new
    {
        codigoEstudiante = codigo,
        promedio = 16.5m,
        materiasAprobadas = 6,
        materiasReprobadas = reprobadas,
        estadoMatricula = matricula
    };

    private static object Lote(Guid loteId, string periodo = "2026-2", params object[] reportes) =>
        new { loteId, codigoPeriodo = periodo, reportes = reportes.Length == 0 ? [Reporte()] : reportes };

    private static async Task<JsonElement> LeerJson(HttpResponseMessage respuesta) =>
        JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement;

    private async Task AsignarCodigoLuciaAsync()
    {
        var respuesta = await EnlaceNorte().PutAsJsonAsync(
            $"/api/v1/seguimiento/universidad/becarios/{Datos.BecaLucia}/codigo-estudiante",
            new { codigoEstudiante = CodigoLucia });
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    /// <summary>Entrega al consumidor los mensajes que el Outbox tiene para él, como haría RabbitMQ.</summary>
    private async Task<IReadOnlyList<ResultadoConsumoEvento>> EntregarLotesAsync()
    {
        await using var db = _bd.CrearContexto();
        var mensajes = await db.OutboxMessages.AsNoTracking()
            .Where(m => m.EventType == "LoteAcademicoRecibido.v1")
            .ToListAsync();

        var resultados = new List<ResultadoConsumoEvento>();
        foreach (var mensaje in mensajes)
        {
            using var alcance = _factory.Services.CreateScope();
            resultados.Add(await alcance.ServiceProvider.GetRequiredService<ProcesadorLotesAcademicos>()
                .ProcesarEventoAsync(mensaje.Id, mensaje.EventType, mensaje.PayloadJson));
        }

        return resultados;
    }

    private async Task<JsonElement> EnviarYProcesarAsync(string periodo = "2026-2", params object[] reportes)
    {
        var loteId = Guid.NewGuid();
        var respuesta = await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(loteId, periodo, reportes));
        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        await EntregarLotesAsync();

        var consulta = await Norte().GetAsync(respuesta.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        return await LeerJson(consulta);
    }

    private async Task<int> ContarReportesAsync()
    {
        await using var db = _bd.CrearContexto();
        return await db.ReportesAcademicos.CountAsync();
    }

    private async Task AsegurarSinLotesAsync()
    {
        await using var db = _bd.CrearContexto();
        Assert.Empty(await db.LotesReportes.ToListAsync());
        Assert.Empty(await db.ReportesAcademicos.ToListAsync());
    }

    // ── Escenarios de HU-24.3 ────────────────────────────────────────────────

    [Fact]
    public async Task HU24_3_E1_RecepcionConConvenioHabilitado_QuedaDisponibleParaEvaluar()
    {
        var loteId = Guid.NewGuid();
        var respuesta = await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(loteId));

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var aceptado = await LeerJson(respuesta);
        Assert.Equal("ACEPTADO", aceptado.GetProperty("estado").GetString());
        Assert.Equal(loteId, aceptado.GetProperty("loteId").GetGuid());
        Assert.Equal(0, await ContarReportesAsync());

        Assert.Equal([ResultadoConsumoEvento.PROCESADO], await EntregarLotesAsync());

        var resultado = await LeerJson(await Norte().GetAsync(respuesta.Headers.Location));
        Assert.Equal("PROCESADO", resultado.GetProperty("estado").GetString());
        var fila = Assert.Single(resultado.GetProperty("resultados").EnumerateArray());
        Assert.Equal("REGISTRADO", fila.GetProperty("resultado").GetString());
        Assert.False(fila.GetProperty("tardio").GetBoolean());
        Assert.False(fila.TryGetProperty("motivo", out _));

        var pendientes = await LeerJson(await Coordinador().GetAsync("/api/v1/seguimiento/evaluaciones-cumplimiento/pendientes"));
        Assert.Contains(Datos.BecaLucia.ToString(), pendientes.GetRawText());
        var reportes = await LeerJson(await Coordinador().GetAsync($"/api/v1/reportes-academicos?becaId={Datos.BecaLucia}"));
        var reporte = Assert.Single(reportes.EnumerateArray());
        Assert.Equal("Universidad del Norte (integración)", reporte.GetProperty("origenDescripcion").GetString());
        Assert.Equal("API_UNIVERSIDAD", reporte.GetProperty("origen").GetString());
    }

    [Fact]
    public async Task HU24_3_E2_ConvenioSinIntercambio_RechazaElEnvio()
    {
        var respuesta = await ClienteApi(Token(Datos.UniversidadSur))
            .PostAsJsonAsync(Ruta(Datos.UniversidadSur), Lote(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(
            "El convenio con esta universidad no incluye intercambio de datos académicos.",
            (await LeerJson(respuesta)).GetProperty("detail").GetString());
        await AsegurarSinLotesAsync();
    }

    [Fact]
    public async Task HU24_3_E3_E4_RechazaSoloLasFilasInvalidas()
    {
        var resultado = await EnviarYProcesarAsync(
            reportes: [Reporte("PEDRO-DEL-SUR"), Reporte(reprobadas: null), Reporte()]);

        Assert.Equal(1, resultado.GetProperty("registrados").GetInt32());
        Assert.Equal(2, resultado.GetProperty("rechazados").GetInt32());
        Assert.Equal(
            [
                "El código de estudiante no corresponde a un becario de esta universidad.",
                "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula."
            ],
            resultado.GetProperty("resultados").EnumerateArray().Take(2).Select(f => f.GetProperty("motivo").GetString()));
        Assert.Equal(1, await ContarReportesAsync());
    }

    [Fact]
    public async Task HU24_3_E5_RecepcionTardia_MuestraLaAlertaAlCoordinador()
    {
        await Coordinador().PostAsJsonAsync(
            "/api/v1/seguimiento/plazos-reporte",
            new { programaId = Datos.BecasIngenieria, codigoPeriodo = "2026-2", fechaLimite = "2027-02-20" });
        _reloj.Ahora = Datos.Caracas(2027, 2, 22, 9);

        var resultado = await EnviarYProcesarAsync();

        Assert.True(resultado.GetProperty("resultados")[0].GetProperty("tardio").GetBoolean());
        var alertas = await LeerJson(await Coordinador().GetAsync("/api/v1/seguimiento/alertas-entrega-tardia"));
        Assert.Equal(
            "Reporte académico de Lucía Pérez entregado tarde (2026-2)",
            Assert.Single(alertas.EnumerateArray()).GetProperty("mensaje").GetString());
    }

    [Fact]
    public async Task HU24_3_E6_PeriodoNoRegistrado_YSeAceptaCuandoS2LoAbre()
    {
        var rechazado = await EnviarYProcesarAsync("2027-1");
        Assert.Equal(
            "El periodo académico no está registrado.",
            rechazado.GetProperty("resultados")[0].GetProperty("motivo").GetString());

        // Periodo abierto que no es el actual: S5 lo conoce por PeriodoAbierto.v1.
        await ProyectarAsync("PeriodoAbierto.v1", new PeriodoAbiertoV1(Guid.NewGuid(), "2027-1", _reloj.AhoraUtc));
        var registrado = await EnviarYProcesarAsync("2027-1");

        Assert.Equal(1, registrado.GetProperty("registrados").GetInt32());
    }

    [Fact]
    public async Task HU24_3_E7_Reenvio_ConservaElReporteRegistrado()
    {
        await EnviarYProcesarAsync();
        _reloj.Ahora = Datos.Caracas(2027, 2, 18, 10);

        var resultado = await EnviarYProcesarAsync();

        Assert.Equal("RECHAZADO", resultado.GetProperty("resultados")[0].GetProperty("resultado").GetString());
        await using var db = _bd.CrearContexto();
        var reporte = await db.ReportesAcademicos.SingleAsync();
        Assert.Equal(Datos.Caracas(2027, 2, 15, 10), reporte.EntregadoUtc);
        Assert.Equal(Datos.UniversidadNorte, reporte.UniversidadOrigenId);
    }

    [Fact]
    public async Task MismoEnvioRepetido_YMensajeDuplicado_RegistranUnaSolaVez()
    {
        var lote = Lote(Guid.NewGuid());

        var primera = await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), lote);
        var segunda = await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), lote);

        Assert.Equal(HttpStatusCode.Accepted, segunda.StatusCode);
        Assert.Equal(await primera.Content.ReadAsStringAsync(), await segunda.Content.ReadAsStringAsync());
        Assert.Equal([ResultadoConsumoEvento.PROCESADO], await EntregarLotesAsync());
        Assert.Equal([ResultadoConsumoEvento.DUPLICADO_OMITIDO], await EntregarLotesAsync());
        Assert.Equal(1, await ContarReportesAsync());
    }

    [Fact]
    public async Task IdentificadorReutilizadoConOtroContenido_Responde409()
    {
        var loteId = Guid.NewGuid();
        await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(loteId));

        var respuesta = await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(loteId, reportes: Reporte("OTRO")));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("LOTE_REUTILIZADO", (await LeerJson(respuesta)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task EnvioIncompleto_Responde400()
    {
        var respuesta = await Norte().PostAsJsonAsync(
            Ruta(Datos.UniversidadNorte), new { loteId = Guid.NewGuid(), codigoPeriodo = "2026-2" });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        await AsegurarSinLotesAsync();
    }

    [Fact]
    public async Task MatriculaNoReconocida_LaVenElCoordinadorYElEnlace()
    {
        var resultado = await EnviarYProcesarAsync(reportes: Reporte(matricula: "Trámite especial"));

        Assert.False(resultado.GetProperty("resultados")[0].GetProperty("estadoMatriculaReconocido").GetBoolean());
        foreach (var cliente in new[] { Coordinador(), EnlaceNorte() })
        {
            var alertas = await LeerJson(await cliente.GetAsync("/api/v1/seguimiento/alertas-matricula-no-reconocida?periodo=2026-2"));
            Assert.Equal("Trámite especial", Assert.Single(alertas.EnumerateArray()).GetProperty("estadoMatricula").GetString());
        }

        var enlaceSur = Interno(Datos.EnlaceSur, "ENLACE_UNIVERSIDAD", universidad: Datos.UniversidadSur);
        var ajenas = await LeerJson(await enlaceSur.GetAsync("/api/v1/seguimiento/alertas-matricula-no-reconocida"));
        Assert.Empty(ajenas.EnumerateArray());
    }

    [Fact]
    public async Task MatriculaNoReconocida_TraeElProgramaYSeFiltraPorEl()
    {
        await EnviarYProcesarAsync(reportes: Reporte(matricula: "Trámite especial"));
        const string ruta = "/api/v1/seguimiento/alertas-matricula-no-reconocida";

        var deIngenieria = await Coordinador().GetAsync($"{ruta}?programaId={Datos.BecasIngenieria}&periodo=2026-2");
        Assert.Equal(HttpStatusCode.OK, deIngenieria.StatusCode);
        var alerta = Assert.Single((await LeerJson(deIngenieria)).EnumerateArray());
        Assert.Equal(Datos.BecasIngenieria, alerta.GetProperty("programaId").GetGuid());

        var ajeno = await Coordinador().GetAsync($"{ruta}?programaId={Datos.BecasArte}");
        Assert.Equal(HttpStatusCode.Forbidden, ajeno.StatusCode);
        Assert.Equal("PROGRAMA_NO_ASIGNADO", (await LeerJson(ajeno)).GetProperty("code").GetString());

        var delEnlace = Assert.Single((await LeerJson(await EnlaceNorte().GetAsync(ruta))).EnumerateArray());
        Assert.Equal(Datos.BecasIngenieria, delEnlace.GetProperty("programaId").GetGuid());
        Assert.Empty((await LeerJson(await EnlaceNorte().GetAsync($"{ruta}?programaId={Datos.BecasArte}"))).EnumerateArray());
    }

    // ── Credencial de la universidad ─────────────────────────────────────────

    public static TheoryData<string> CredencialesInvalidas() =>
        ["sin token", "firma ajena", "vencido", "otra audiencia", "otro emisor", "sin firma"];

    [Theory]
    [MemberData(nameof(CredencialesInvalidas))]
    public async Task CredencialInvalida_Responde401YNoRegistraNada(string caso)
    {
        var token = caso switch
        {
            "sin token" => null,
            "firma ajena" => Token(Datos.UniversidadNorte, clave: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "keycloak" }),
            "vencido" => Token(Datos.UniversidadNorte, vence: TimeSpan.FromMinutes(-10)),
            "otra audiencia" => Token(Datos.UniversidadNorte, audiencia: "otra-api"),
            "otro emisor" => Token(Datos.UniversidadNorte, emisor: "https://falso/realms/ascenso"),
            _ => SinFirma(Token(Datos.UniversidadNorte))
        };
        var cliente = ClienteApi(token);
        // Las cabeceras del BFF no sustituyen a la credencial.
        cliente.DefaultRequestHeaders.Add("X-Actor-Usuario-Id", Datos.EnlaceNorteA.ToString());
        cliente.DefaultRequestHeaders.Add("X-Actor-Rol", "ENLACE_UNIVERSIDAD");
        cliente.DefaultRequestHeaders.Add("X-Actor-Universidad-Id", Datos.UniversidadNorte.ToString());

        var envio = await cliente.PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(Guid.NewGuid()));
        var consulta = await cliente.GetAsync($"{Ruta(Datos.UniversidadNorte)}/lotes/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, envio.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, consulta.StatusCode);
        await AsegurarSinLotesAsync();
    }

    private static string SinFirma(string token)
    {
        var cabecera = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        return $"{cabecera}.{token.Split('.')[1]}.";
    }

    [Fact]
    public async Task TokenSinPermisoSinUniversidadODeOtra_Responde403()
    {
        var sinPermiso = ClienteApi(Token(Datos.UniversidadNorte, permiso: "otro.permiso"));
        var sinUniversidad = ClienteApi(Token(null));
        var deOtra = ClienteApi(Token(Datos.UniversidadSur));

        foreach (var cliente in new[] { sinPermiso, sinUniversidad, deOtra })
        {
            var respuesta = await cliente.PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(Guid.NewGuid()));
            Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        }

        await AsegurarSinLotesAsync();
    }

    [Fact]
    public async Task OtraUniversidad_NoVeElResultadoDelLote()
    {
        var loteId = Guid.NewGuid();
        await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(loteId));

        var sur = ClienteApi(Token(Datos.UniversidadSur));

        Assert.Equal(HttpStatusCode.NotFound, (await sur.GetAsync($"{Ruta(Datos.UniversidadSur)}/lotes/{loteId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sur.GetAsync($"{Ruta(Datos.UniversidadNorte)}/lotes/{loteId}")).StatusCode);
    }

    [Fact]
    public async Task ElTokenDeLaUniversidad_NoAbreLasDemasRutasDeS5()
    {
        var respuesta = await Norte().GetAsync("/api/v1/seguimiento/periodos");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ── Persistencia y referencias ───────────────────────────────────────────

    [Fact]
    public async Task DosProcesosSimultaneos_RegistranUnSoloReportePorApi()
    {
        await using var primero = _bd.CrearContexto();
        await using var segundo = _bd.CrearContexto();
        await AgregarReporteApiAsync(primero);
        await AgregarReporteApiAsync(segundo);

        await new UnidadTrabajoSeguimientoEfCore(primero).ConfirmarDecisionAsync(CrearDecision(), []);
        await Assert.ThrowsAsync<ExcepcionReporteApiDuplicado>(
            () => new UnidadTrabajoSeguimientoEfCore(segundo).ConfirmarDecisionAsync(CrearDecision(), []));

        Assert.Equal(1, await ContarReportesAsync());
        await using var db = _bd.CrearContexto();
        Assert.Single(await db.RegistrosDecision.ToListAsync());
    }

    [Fact]
    public async Task FilaResueltaPorOtroProceso_NoSePisa()
    {
        var loteId = Guid.NewGuid();
        await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(loteId));
        await using var atrasado = _bd.CrearContexto();
        var fila = await new AlmacenLotesEfCore(atrasado).ObtenerFilaAsync(Datos.UniversidadNorte, loteId, 1);
        await EntregarLotesAsync();

        fila!.CerrarSinNuevos("Resultado atrasado");
        await Assert.ThrowsAsync<ExcepcionReporteApiDuplicado>(() => new UnidadTrabajoSeguimientoEfCore(atrasado).ConfirmarAsync([]));

        await using var db = _bd.CrearContexto();
        Assert.Equal(ResultadoFila.REGISTRADO, (await db.FilasLoteReportes.SingleAsync()).Resultado);
    }

    [Fact]
    public async Task MismoCodigoAsignadoALaVezADosPersonas_SoloLoConservaUna()
    {
        var almacen = _bd.CrearContexto();
        await using (almacen)
        {
            await new CodigosEstudianteEfCore(almacen).AsignarAsync(
                Datos.UniversidadNorte, Guid.NewGuid(), new CodigoEstudiante(CodigoLucia), Datos.EnlaceNorteB, _reloj.AhoraUtc);
            await Assert.ThrowsAsync<ExcepcionCodigoEnUso>(() => new UnidadTrabajoSeguimientoEfCore(almacen).ConfirmarAsync([]));
        }

        await using var db = _bd.CrearContexto();
        Assert.Equal(Datos.UsuarioLucia, (await db.CodigosEstudiante.SingleAsync()).PostulanteId);
    }

    [Fact]
    public async Task Convenio_SeActualizaConS2YDescartaUnaFotoAnterior()
    {
        var ahora = _reloj.AhoraUtc;
        await ProyectarAsync(
            "ConvenioUniversidadActualizado.v1",
            new ConvenioUniversidadActualizadoV1(Datos.UniversidadNorte, "Universidad del Norte", "MANUAL", ahora));
        await ProyectarAsync(
            "ConvenioUniversidadActualizado.v1",
            new ConvenioUniversidadActualizadoV1(Datos.UniversidadNorte, "Nombre viejo", "API", ahora.AddDays(-1)));

        var respuesta = await Norte().PostAsJsonAsync(Ruta(Datos.UniversidadNorte), Lote(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        await using var db = _bd.CrearContexto();
        Assert.Equal(
            "Universidad del Norte",
            (await db.ReferenciasUniversidades.SingleAsync(u => u.UniversidadId == Datos.UniversidadNorte)).Nombre);
    }

    [Fact]
    public async Task CodigoDeEstudiante_LoVeElEnlaceYNoSeAsignaABecariosAjenos()
    {
        var lista = await LeerJson(await EnlaceNorte().GetAsync("/api/v1/seguimiento/universidad/becarios"));
        Assert.Equal(CodigoLucia, Assert.Single(lista.EnumerateArray()).GetProperty("codigoEstudiante").GetString());

        var ajeno = await EnlaceNorte().PutAsJsonAsync(
            $"/api/v1/seguimiento/universidad/becarios/{Datos.BecaPedro}/codigo-estudiante", new { codigoEstudiante = "S-1" });

        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
    }

    private async Task ProyectarAsync(string tipo, object payload)
    {
        using var alcance = _factory.Services.CreateScope();
        Assert.Equal(
            ResultadoConsumoEvento.PROCESADO,
            await alcance.ServiceProvider.GetRequiredService<ProyectorReferenciasSeguimiento>().ProcesarEventoAsync(
                Guid.NewGuid(), tipo, JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))));
    }

    private async Task AgregarReporteApiAsync(SeguimientoDbContext db) =>
        await db.ReportesAcademicos.AddAsync(ReporteAcademico.Registrar(
            Guid.NewGuid(), Datos.BecaLucia, new CodigoPeriodo("2026-2"), 15m, 5, 0, "Inscrito",
            OrigenReporte.API_UNIVERSIDAD, Datos.UniversidadNorte, CuentaNorte, null, _reloj.AhoraUtc,
            new ClasificadorEstadoMatricula()));

    private RegistroDecision CrearDecision() =>
        RegistroDecision.Crear(
            TipoDecision.REPORTE_ACADEMICO,
            SujetoRef.DesdeGuid(
                TipoSujeto.BECA, Datos.BecaLucia),
            ActorDecision.Usuario(CuentaNorte, EmisorUniversidad.Rol),
            _reloj.AhoraUtc,
            "Reporte de prueba",
            "S5",
            Guid.NewGuid());
}
