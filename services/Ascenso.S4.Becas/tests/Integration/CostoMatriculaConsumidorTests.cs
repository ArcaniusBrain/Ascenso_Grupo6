using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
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
/// Verifica el consumo idempotente y ordenado de <c>CostoMatriculaVigente.v1</c> desde S2 hacia S4
/// (HU-14.2 -> HU-16.1, C2), tanto en JSON directo como en sobre <c>IntegrationEventEnvelope</c>, y el flujo
/// completo hasta <c>AceptarOferta</c> (SQLite, reloj fijo).
/// </summary>
public sealed class CostoMatriculaConsumidorTests : IAsyncLifetime
{
    private static readonly Guid Universidad = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly DateTimeOffset BaseUtc = new(2026, 9, 10, 14, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RelojFijo _reloj = new(BaseUtc);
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
                services.AddDbContext<BecaDbContext>(options => options.UseSqlite(_conexion));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.ReferenciasProgramas.Add(new ReferenciaPrograma(
                Ingenieria,
                "Becas Ingeniería",
                Alcance.Completo,
                ModalidadPago.Mensual,
                exigeCompromiso: false,
                tieneCondicionesPermanencia: true,
                promedioMinimo: "15.0",
                horasServicio: 20,
                reportesExigidos: "Notas semestrales"));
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

    [Fact]
    public async Task Aceptacion_Exitosa_Tras_Recibir_Costo_Matricula_Vigente()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, monto: 1500m);

        // Sin costo de matrícula proyectado, aceptar falla con COSTO_MATRICULA_NO_DISPONIBLE.
        var falloPrevio = await AceptarAsync(oferta.Id, postulanteId);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, falloPrevio.StatusCode);
        Assert.Contains("COSTO_MATRICULA_NO_DISPONIBLE", await falloPrevio.Content.ReadAsStringAsync());

        // S2 publica CostoMatriculaVigente.v1 como JSON directo (sin sobre).
        var payloadDirecto = JsonSerializer.Serialize(
            new CostoMatriculaVigenteV1(Universidad, "2026-2", 2000m, "USD", VersionRegistro: 1, BaseUtc),
            JsonOptions);

        using (var scope = _factory.Services.CreateScope())
        {
            var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorCostoMatricula>();
            var res = await procesador.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProcesadorCostoMatricula.EventoCostoMatriculaVigente,
                payloadDirecto);
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, res);
        }

        // Ahora la aceptación procede usando el costo proyectado automáticamente.
        var aceptada = await AceptarAsync(oferta.Id, postulanteId);
        Assert.Equal(HttpStatusCode.OK, aceptada.StatusCode);
        var dto = await aceptada.Content.ReadFromJsonAsync<ResultadoOperacionOferta>(JsonOptions);
        Assert.NotNull(dto);
        Assert.Equal("Aceptada", dto!.Estado);
        Assert.Equal("Activa", dto.EstadoBeca);
    }

    [Fact]
    public async Task Actualizacion_Costo_Vigente_Y_Descarte_De_Desordenados_O_Duplicados()
    {
        var eventoV2Id = Guid.NewGuid();

        // 1) Llega versión 2 dentro del sobre IntegrationEventEnvelope.
        var sobreV2 = CrearSobre(
            eventoV2Id,
            new CostoMatriculaVigenteV1(Universidad, "2026-2", 2500m, "usd", VersionRegistro: 2, BaseUtc));

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(eventoV2Id, sobreV2));

        // 2) Reentrega exacta del mismo EventId -> DUPLICADO_OMITIDO.
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await ProcesarAsync(eventoV2Id, sobreV2));

        // 3) Llega versión 1 (anterior) con otro EventId -> PROCESADO en Inbox pero no retrocede el valor vigente.
        var v1 = JsonSerializer.Serialize(
            new CostoMatriculaVigenteV1(Universidad, "2026-2", 1800m, "USD", VersionRegistro: 1, BaseUtc.AddMinutes(-5)),
            JsonOptions);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(Guid.NewGuid(), v1));

        await using (var db = Db())
        {
            var actual = await db.CostosMatriculaVigentes.SingleAsync();
            Assert.Equal(2500m, actual.MontoCantidad);
            Assert.Equal("USD", actual.Moneda);
            Assert.Equal(2, actual.VersionRegistro);
        }

        // 4) Llega versión 3 con el MISMO timestamp que v2 -> actualiza por VersionRegistro mayor.
        var v3 = JsonSerializer.Serialize(
            new CostoMatriculaVigenteV1(Universidad, "2026-2", 3100m, "USD", VersionRegistro: 3, BaseUtc),
            JsonOptions);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(Guid.NewGuid(), v3));

        await using (var db = Db())
        {
            var actual = await db.CostosMatriculaVigentes.SingleAsync();
            Assert.Equal(3100m, actual.MontoCantidad);
            Assert.Equal(3, actual.VersionRegistro);

            var consulta = new ConsultaCostoMatriculaEfCore(db);
            var tope = await consulta.ObtenerTopeVigenteAsync(Universidad, "2026-2");
            Assert.NotNull(tope);
            Assert.Equal(3100m, tope!.Cantidad);
            Assert.Equal("USD", tope.Moneda);
            Assert.Equal(3, await db.InboxMessages.CountAsync(m => m.ConsumerName == ProcesadorCostoMatricula.NombreConsumidor));
        }
    }

    private async Task<ResultadoConsumoEvento> ProcesarAsync(Guid eventId, string json)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ProcesadorCostoMatricula>()
            .ProcesarEventoAsync(eventId, ProcesadorCostoMatricula.EventoCostoMatriculaVigente, json);
    }

    private async Task<Oferta> SembrarOfertaAsync(Guid postulanteId, decimal monto)
    {
        var oferta = new Oferta(
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulanteId,
            Ingenieria,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(monto, "USD"),
            4,
            exigeCompromiso: false,
            new CondicionesPermanencia(15.0m, 20, "Notas semestrales"),
            new FechaLimite(new DateOnly(2026, 10, 15)),
            "firebase://ofertas/carta.pdf");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync();
        return oferta;
    }

    private async Task<HttpResponseMessage> AceptarAsync(Guid ofertaId, Guid postulanteId)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/ofertas/{ofertaId}/aceptar")
        {
            Content = JsonContent.Create(new { operationId = Guid.NewGuid() })
        };
        req.Headers.Add("X-Actor-Usuario-Id", postulanteId.ToString("D"));
        req.Headers.Add("X-Actor-Rol", "POSTULANTE");
        return await _client.SendAsync(req);
    }

    private static string CrearSobre(Guid eventId, CostoMatriculaVigenteV1 payload) =>
        JsonSerializer.Serialize(new
        {
            eventId,
            eventType = ProcesadorCostoMatricula.EventoCostoMatriculaVigente,
            schemaVersion = 1,
            aggregateId = payload.UniversidadId,
            occurredAtUtc = payload.VigenteDesdeUtc.ToUniversalTime(),
            producer = "S2",
            correlationId = Guid.NewGuid(),
            causationId = Guid.NewGuid(),
            payload
        }, JsonOptions);

    private BecaDbContext Db() =>
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private sealed class RelojFijo(DateTimeOffset actual) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => actual.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
