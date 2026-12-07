using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas HTTP E2E para GET /api/v1/becas/{becaId}/compromiso y POST /api/v1/becas/{becaId}/compromiso/firmar (HU-17.2).
/// </summary>
public sealed class CompromisoBecaApiTests : IAsyncLifetime
{
    private static readonly Guid BecarioTitular = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtroBecario = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Coordinador = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid ProgramaConCompromiso = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid ProgramaSinCompromiso = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid UniversidadId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly RelojFijoIntegracion _reloj = new(new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.FromHours(-4)));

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
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>((sp, options) =>
                {
                    options.UseSqlite(_conexion);
                    options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());
                });
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();

            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(
                    ProgramaConCompromiso,
                    "Becas Ingeniería",
                    Alcance.Completo,
                    ModalidadPago.PorPeriodo,
                    exigeCompromiso: true,
                    tieneCondicionesPermanencia: true,
                    promedioMinimo: "15.0",
                    horasServicio: 20,
                    reportesExigidos: "Notas y constancia",
                    condicionesCompromiso: "Cumplir 20 horas de servicio comunitario por periodo y mantener código de ética."),
                new ReferenciaPrograma(
                    ProgramaSinCompromiso,
                    "Becas Artes",
                    Alcance.Parcial,
                    ModalidadPago.PorPeriodo,
                    exigeCompromiso: false,
                    tieneCondicionesPermanencia: false));
            await db.SaveChangesAsync();
        }

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private async Task<Guid> SembrarBecaAsync(
        Guid postulanteId,
        Guid programaId,
        bool exigeCompromiso,
        EstadoBeca estado = EstadoBeca.Otorgada)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        var beca = new Beca(
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            ModalidadPago.PorPeriodo,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1500m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadId,
            exigeCompromiso: exigeCompromiso);

        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private static HttpRequestMessage CrearRequest(
        HttpMethod method,
        string url,
        Guid? usuarioId = null,
        string? rol = null,
        Guid? programaAsignado = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (usuarioId is { } uid)
        {
            req.Headers.Add("X-Actor-Usuario-Id", uid.ToString("D"));
        }

        if (!string.IsNullOrWhiteSpace(rol))
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }

        if (programaAsignado is { } pid)
        {
            req.Headers.Add("X-Actor-Programas", pid.ToString("D"));
        }

        return req;
    }

    [Fact]
    public async Task SinActor_Retorna401EnConsultaYFirma()
    {
        var becaId = await SembrarBecaAsync(BecarioTitular, ProgramaConCompromiso, exigeCompromiso: true);

        var getResp = await _client.SendAsync(CrearRequest(HttpMethod.Get, $"/api/v1/becas/{becaId}/compromiso"));
        var postResp = await _client.SendAsync(CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaId}/compromiso/firmar"));

        Assert.Equal(HttpStatusCode.Unauthorized, getResp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, postResp.StatusCode);
    }

    [Fact]
    public async Task Autorizacion_BloqueaCon403AOtroBecarioYCoordinadorAlFirmarYATerceroAlConsultar()
    {
        var becaId = await SembrarBecaAsync(BecarioTitular, ProgramaConCompromiso, exigeCompromiso: true);

        var consultaTercero = await _client.SendAsync(
            CrearRequest(HttpMethod.Get, $"/api/v1/becas/{becaId}/compromiso", OtroBecario, "BECARIO"));
        Assert.Equal(HttpStatusCode.Forbidden, consultaTercero.StatusCode);

        var firmaOtroBecario = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaId}/compromiso/firmar", OtroBecario, "BECARIO"));
        Assert.Equal(HttpStatusCode.Forbidden, firmaOtroBecario.StatusCode);

        var firmaCoordinador = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaId}/compromiso/firmar", Coordinador, "COORDINADOR", ProgramaConCompromiso));
        Assert.Equal(HttpStatusCode.Forbidden, firmaCoordinador.StatusCode);

        // El coordinador del programa sí puede consultar (solo lectura: PuedeFirmar = false).
        var consultaCoordinador = await _client.SendAsync(
            CrearRequest(HttpMethod.Get, $"/api/v1/becas/{becaId}/compromiso", Coordinador, "COORDINADOR", ProgramaConCompromiso));
        Assert.Equal(HttpStatusCode.OK, consultaCoordinador.StatusCode);
        var dtoCoord = await consultaCoordinador.Content.ReadFromJsonAsync<EstadoCompromisoBecaDto>(JsonOpts);
        Assert.NotNull(dtoCoord);
        Assert.True(dtoCoord!.Pendiente);
        Assert.False(dtoCoord.PuedeFirmar);
    }

    [Fact]
    public async Task FlujoCompleto_ConsultarPendiente_FirmarActivaBecaYRegistraOutboxYDecision_YDobleFirmaDa409()
    {
        var becaId = await SembrarBecaAsync(BecarioTitular, ProgramaConCompromiso, exigeCompromiso: true);

        var getPendiente = await _client.SendAsync(
            CrearRequest(HttpMethod.Get, $"/api/v1/becas/{becaId}/compromiso", BecarioTitular, "BECARIO"));
        Assert.Equal(HttpStatusCode.OK, getPendiente.StatusCode);
        var estadoPendiente = await getPendiente.Content.ReadFromJsonAsync<EstadoCompromisoBecaDto>(JsonOpts);
        Assert.Equal(BecarioTitular, estadoPendiente!.PostulanteId);
        Assert.Equal("Pendiente", estadoPendiente.EstadoCompromiso);
        Assert.True(estadoPendiente.ExigeCompromiso);
        Assert.True(estadoPendiente.Pendiente);
        Assert.False(estadoPendiente.Firmado);
        Assert.True(estadoPendiente.PuedeFirmar);
        Assert.Equal("Cumplir 20 horas de servicio comunitario por periodo y mantener código de ética.", estadoPendiente.Condiciones);

        var postFirmar = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaId}/compromiso/firmar", BecarioTitular, "BECARIO"));
        Assert.Equal(HttpStatusCode.OK, postFirmar.StatusCode);
        var firmado = await postFirmar.Content.ReadFromJsonAsync<CompromisoFirmadoDto>(JsonOpts);
        Assert.Equal("Activa", firmado!.EstadoBeca);
        Assert.Equal(1, firmado.Version);
        Assert.Equal("Cumplir 20 horas de servicio comunitario por periodo y mantener código de ética.", firmado.Condiciones);

        // Verificar Outbox + RegistroDecision en BD
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            var outbox = await db.OutboxMessages.SingleAsync(m => m.EventType == "BecaActivada.v1");
            Assert.Contains(becaId.ToString("D"), outbox.PayloadJson);
            Assert.Contains(UniversidadId.ToString("D"), outbox.PayloadJson);

            var decision = await db.RegistrosDecision.SingleAsync(r => r.Tipo == TipoDecision.COMPROMISO_FIRMADO);
            Assert.Equal(becaId.ToString("D"), decision.Sujeto.Id);

            // E8: actualizar condiciones del programa no altera el registro histórico firmado.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE referencia_programas SET condiciones_compromiso = {"TEXTO MODIFICADO"} WHERE programa_id = {ProgramaConCompromiso}");
        }

        var getFirmado = await _client.SendAsync(
            CrearRequest(HttpMethod.Get, $"/api/v1/becas/{becaId}/compromiso", BecarioTitular, "BECARIO"));
        Assert.Equal(HttpStatusCode.OK, getFirmado.StatusCode);
        var dtoFirmado = await getFirmado.Content.ReadFromJsonAsync<EstadoCompromisoBecaDto>(JsonOpts);
        Assert.Equal(BecarioTitular, dtoFirmado!.PostulanteId);
        Assert.Equal("Firmado", dtoFirmado.EstadoCompromiso);
        Assert.True(dtoFirmado.Firmado);
        Assert.False(dtoFirmado.Pendiente);
        Assert.False(dtoFirmado.PuedeFirmar);
        Assert.Equal("Cumplir 20 horas de servicio comunitario por periodo y mantener código de ética.", dtoFirmado.Condiciones);

        // E5: doble firma -> 409 Conflict
        var dobleFirma = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaId}/compromiso/firmar", BecarioTitular, "BECARIO"));
        Assert.Equal(HttpStatusCode.Conflict, dobleFirma.StatusCode);
    }

    [Fact]
    public async Task ConflictosYUnprocessable_BecaRevocadaDa409YProgramaSinCompromisoDa422()
    {
        var becaRevocadaId = await SembrarBecaAsync(BecarioTitular, ProgramaConCompromiso, exigeCompromiso: true, EstadoBeca.Revocada);
        var respRevocada = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaRevocadaId}/compromiso/firmar", BecarioTitular, "BECARIO"));
        Assert.Equal(HttpStatusCode.Conflict, respRevocada.StatusCode);

        var becaSinCompromisoId = await SembrarBecaAsync(BecarioTitular, ProgramaSinCompromiso, exigeCompromiso: false, EstadoBeca.Activa);
        var respSinCompromiso = await _client.SendAsync(
            CrearRequest(HttpMethod.Post, $"/api/v1/becas/{becaSinCompromisoId}/compromiso/firmar", BecarioTitular, "BECARIO"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respSinCompromiso.StatusCode);
    }
}
