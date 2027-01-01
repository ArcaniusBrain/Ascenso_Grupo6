using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.S4.Becas.Infrastructure.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas de integración de la frontera privada S3 -> S4 (<c>GET /internal/v1/beneficios-persona/{personaId}/vigentes</c>)
/// y del consumidor Inbox de referencias externas (<c>PostulacionSeleccionada.v1</c>, <c>UsuarioRegistrado.v1</c>,
/// <c>ConvenioUniversidadActualizado.v1</c>).
/// </summary>
public sealed class IntegracionBeneficiosYReferenciasTests : IAsyncLifetime
{
    private const string ClaveInternaS4Prueba = "clave-interna-s4-integracion-beneficios-32-bytes";
    private static readonly DateTimeOffset Ahora = new(2026, 10, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RelojFijo _reloj = new(Ahora);
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.UseSetting("SeguridadInterna:SigningKey", ClaveInternaS4Prueba);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>(options => options.UseSqlite(_conexion));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    [Fact]
    public async Task BeneficiosPersonaInterno_ExigeScopeYDevuelveVigentesExcluyendoRevocadasYConcluidas()
    {
        var personaId = Guid.NewGuid();
        var programaActivoId = Guid.NewGuid();
        var programaRevocadoId = Guid.NewGuid();
        var programaOfertaId = Guid.NewGuid();
        var becaActivaId = Guid.NewGuid();
        var becaRevocadaId = Guid.NewGuid();
        var becaInactivaId = Guid.NewGuid();
        var ofertaPendienteId = Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(programaActivoId, "Becas Ingeniería", Alcance.Completo),
                new ReferenciaPrograma(programaRevocadoId, "Becas Salud", Alcance.Parcial),
                new ReferenciaPrograma(programaOfertaId, "Becas Arte", Alcance.Parcial));

            var becaActiva = new Beca(
                becaActivaId,
                personaId,
                programaActivoId,
                Guid.NewGuid(),
                EstadoBeca.Activa,
                Alcance.Completo,
                ModalidadPago.PorPeriodo,
                tramos: [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);

            var becaRevocada = new Beca(
                becaRevocadaId,
                personaId,
                programaRevocadoId,
                Guid.NewGuid(),
                EstadoBeca.Revocada,
                Alcance.Parcial,
                ModalidadPago.PorPeriodo,
                tramos: [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(500m, "USD"), OrigenTramo.Oferta)]);

            var becaInactiva = new Beca(
                becaInactivaId,
                personaId,
                programaRevocadoId,
                Guid.NewGuid(),
                EstadoBeca.Inactiva,
                Alcance.Completo,
                ModalidadPago.PorPeriodo,
                tramos: [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(900m, "USD"), OrigenTramo.Oferta)]);

            var ofertaPendiente = new Oferta(
                ofertaPendienteId,
                Guid.NewGuid(),
                personaId,
                programaOfertaId,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CodigoPeriodo("2026-2"),
                new Dinero(400m, "USD"),
                2,
                exigeCompromiso: false,
                new CondicionesPermanencia(15m, 0, "Semestral"),
                new FechaLimite(new DateOnly(2026, 11, 1)),
                estado: EstadoOferta.Pendiente);

            db.Becas.AddRange(becaActiva, becaRevocada, becaInactiva);
            db.Ofertas.Add(ofertaPendiente);
            await db.SaveChangesAsync();
        }

        var ruta = $"/internal/v1/beneficios-persona/{personaId}/vigentes?codigoPeriodo=2026-2";

        // 1. Sin Bearer -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync(ruta)).StatusCode);

        // 1b. Token sin firma válida / expirado -> 401
        using (var reqFirmaInvalida = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqFirmaInvalida.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CrearTokenServicio(ValidadorScopeInternoS4.ScopeConsultarBeneficios, claveFirma: "otra-clave-invalida-de-32-caracteres"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(reqFirmaInvalida)).StatusCode);
        }

        using (var reqExpirado = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqExpirado.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CrearTokenServicio(ValidadorScopeInternoS4.ScopeConsultarBeneficios, expUtc: Ahora.AddMinutes(-10)));
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(reqExpirado)).StatusCode);
        }

        // 2. Scope incorrecto -> 403
        using (var reqMalScope = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqMalScope.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CrearTokenServicio("ofertas.consultar-vinculo"));
            Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(reqMalScope)).StatusCode);
        }

        // 3. Scope correcto (beneficios.consultar) -> 200 con beca Activa + oferta Pendiente, sin Revocada
        using (var reqOk = new HttpRequestMessage(HttpMethod.Get, ruta))
        {
            reqOk.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CrearTokenServicio(ValidadorScopeInternoS4.ScopeConsultarBeneficios));
            var resp = await _client.SendAsync(reqOk);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

            var dto = await resp.Content.ReadFromJsonAsync<BeneficiosVigentesPersonaDto>(JsonOptions);
            Assert.NotNull(dto);
            Assert.True(dto.TieneBecaActiva);
            Assert.Equal(2, dto.Beneficios.Count);
            Assert.Contains(dto.Beneficios, b => b.BecaId == becaActivaId && b.Alcance == "COMPLETO" && b.MontoPeriodo == 1200m);
            Assert.Contains(dto.Beneficios, b => b.OfertaId == ofertaPendienteId && b.Estado == "OfertaPendiente" && b.MontoPeriodo == 400m);
            Assert.DoesNotContain(dto.Beneficios, b => b.BecaId == becaRevocadaId);
            Assert.DoesNotContain(dto.Beneficios, b => b.BecaId == becaInactivaId);
        }

        // 4. Otro periodo sin beneficios -> TieneBecaActiva = false
        using (var reqOtroPeriodo = new HttpRequestMessage(HttpMethod.Get, $"/internal/v1/beneficios-persona/{personaId}/vigentes?codigoPeriodo=2027-1"))
        {
            reqOtroPeriodo.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CrearTokenServicio(ValidadorScopeInternoS4.ScopeConsultarBeneficios));
            var dto = await (await _client.SendAsync(reqOtroPeriodo)).Content.ReadFromJsonAsync<BeneficiosVigentesPersonaDto>(JsonOptions);
            Assert.NotNull(dto);
            Assert.False(dto.TieneBecaActiva);
            Assert.Empty(dto.Beneficios);
        }
    }

    [Fact]
    public async Task ProcesadorReferenciasExternasS4_ProyectaPostulacionUsuarioYUniversidadConIdempotenciaInbox()
    {
        var postulacionId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();

        using var scope = _factory.Services.CreateScope();
        var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorReferenciasExternasS4>();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();

        // 1. PostulacionSeleccionada.v1 (desde S3) + duplicado
        var evSel = Guid.NewGuid();
        var jsonSel = JsonSerializer.Serialize(
            new PostulacionSeleccionadaV1(postulacionId, postulanteId, programaId, cicloId, "2026-2", "RANKING"),
            JsonOptions);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(evSel, "PostulacionSeleccionada.v1", jsonSel));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await procesador.ProcesarEventoAsync(evSel, "PostulacionSeleccionada.v1", jsonSel));

        // 2. UsuarioRegistrado.v1 (desde S1)
        var evUsr = Guid.NewGuid();
        var jsonUsr = JsonSerializer.Serialize(
            new UsuarioRegistradoV1(postulanteId, "V-25111222", "maria@ucab.edu.ve", "+584141112233", "POSTULANTE"),
            JsonOptions);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(evUsr, "UsuarioRegistrado.v1", jsonUsr));

        // 3. ConvenioUniversidadActualizado.v1 (desde S2, actualiza nombre en segundo evento)
        var jsonUni1 = JsonSerializer.Serialize(
            new ConvenioUniversidadActualizadoV1(universidadId, "UCAB", "API", Ahora),
            JsonOptions);
        var jsonUni2 = JsonSerializer.Serialize(
            new ConvenioUniversidadActualizadoV1(universidadId, "Universidad Católica Andrés Bello", "API", Ahora.AddMinutes(5)),
            JsonOptions);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(Guid.NewGuid(), "ConvenioUniversidadActualizado.v1", jsonUni1));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(Guid.NewGuid(), "ConvenioUniversidadActualizado.v1", jsonUni2));

        // 4. ProgramaActualizado.v1 + CompromisoRequerido.v1 + CondicionesPermanenciaConfiguradas.v1 + AporteRegistrado.v1
        var jsonProg = JsonSerializer.Serialize(
            new ProgramaActualizadoV1(programaId, "Becas Ingeniería", "COMPLETO", "DIRECTO_UNIVERSIDAD", 1500m, "USD", 8, 25, "2026-2", false, 1, Ahora),
            JsonOptions);
        var jsonComp = JsonSerializer.Serialize(
            new CompromisoRequeridoV1(programaId, true, "Servicio comunitario 20h", Ahora.AddMinutes(1)),
            JsonOptions);
        var jsonCond = JsonSerializer.Serialize(
            new CondicionesPermanenciaConfiguradasV1(programaId, 15.5m, true, 20, ["Notas"], 12, "Renovación semestral", Ahora.AddMinutes(2)),
            JsonOptions);
        var jsonAporte = JsonSerializer.Serialize(
            new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Fundación", programaId, "2026-2", 50000m, "USD", Ahora.AddMinutes(3)),
            JsonOptions);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(Guid.NewGuid(), "ProgramaActualizado.v1", jsonProg));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(Guid.NewGuid(), "CompromisoRequerido.v1", jsonComp));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(Guid.NewGuid(), "CondicionesPermanenciaConfiguradas.v1", jsonCond));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await procesador.ProcesarEventoAsync(Guid.NewGuid(), "AporteRegistrado.v1", jsonAporte));

        var sel = await db.PostulacionesSeleccionadas.SingleAsync(p => p.PostulacionId == postulacionId);
        Assert.Equal(postulanteId, sel.PostulanteId);
        Assert.Equal("2026-2", sel.CodigoPeriodo);
        Assert.Equal("RANKING", sel.OrigenSeleccion);

        var persona = await db.ReferenciasPersonas.SingleAsync(p => p.PersonaId == postulanteId);
        Assert.Equal("V-25111222", persona.Cedula);

        var uni = await db.ReferenciasUniversidades.SingleAsync(u => u.UniversidadId == universidadId);
        Assert.Equal("Universidad Católica Andrés Bello", uni.Nombre);

        var prog = await db.ReferenciasProgramas.SingleAsync(p => p.ProgramaId == programaId);
        Assert.Equal("Becas Ingeniería", prog.Nombre);
        Assert.Equal(Alcance.Completo, prog.Alcance);
        Assert.Equal(ModalidadPago.DirectoUniversidad, prog.Modalidad);
        Assert.Equal(1500m, prog.MontoPorPeriodo);
        Assert.True(prog.ExigeCompromiso);
        Assert.Equal("Servicio comunitario 20h", prog.CondicionesCompromiso);
        Assert.True(prog.TieneCondicionesPermanencia);
        Assert.Equal("15.5", prog.PromedioMinimo);
        Assert.Equal(20, prog.HorasServicio);
        Assert.Equal(50000m, prog.PresupuestoAprobado);

        Assert.Equal(8, await db.InboxMessages.CountAsync(i => i.ConsumerName == ProcesadorReferenciasExternasS4.NombreConsumidor));
    }

    [Fact]
    public void CifradorDatosPagoAesGcm_FallaEnProduccionSinClaveYPermiteDesarrollo()
    {
        var configVacia = new ConfigurationBuilder().Build();

        // En Production sin Seguridad:DatosPagoClaveBase64 -> fail-fast (H-1)
        Assert.Throws<InvalidOperationException>(() =>
            new CifradorDatosPagoAesGcm(configVacia, new EntornoPrueba(Environments.Production)));

        // En Development -> clave efímera funcional
        var devCifrador = new CifradorDatosPagoAesGcm(configVacia, new EntornoPrueba(Environments.Development));
        var cifrado = devCifrador.Cifrar("01020304050607080900");
        Assert.Equal("01020304050607080900", devCifrador.Descifrar(cifrado));
    }

    private static string CrearTokenServicio(
        string scope,
        string? claveFirma = null,
        DateTimeOffset? expUtc = null)
    {
        static string B64(byte[] bytes) => Convert.ToBase64String(bytes)
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

        var exp = (expUtc ?? Ahora.AddMinutes(10)).ToUnixTimeSeconds();
        var header = B64(Encoding.UTF8.GetBytes("""{"alg":"HS256","typ":"JWT"}"""));
        var payload = B64(Encoding.UTF8.GetBytes($$"""{"sub":"ascenso-s3","scope":"{{scope}}","exp":{{exp}}}"""));
        var contenido = $"{header}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(claveFirma ?? ClaveInternaS4Prueba));
        var firma = B64(hmac.ComputeHash(Encoding.UTF8.GetBytes(contenido)));
        return $"{contenido}.{firma}";
    }

    private sealed class EntornoPrueba(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Ascenso.S4.Becas.IntegrationTests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahoraUtc;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(ahoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
