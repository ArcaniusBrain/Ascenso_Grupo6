using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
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
/// De punta a punta en S4: <c>PeriodoMarcadoActual.v1</c> de S2 → inicio pendiente → proceso programado → beca Activa
/// con su RegistroDecision y <c>BecaActivada.v1</c> en el Outbox (HU-38.2, HU-26.2; SQLite, reloj fijo). Cada prueba
/// nombra el escenario de openspec/changes/activar-becas-renovadas-al-iniciar-periodo/specs/renovaciones/spec.md.
/// </summary>
public sealed class InicioPeriodoTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Marcado = new(2027, 1, 18, 9, 0, 0, TimeSpan.FromHours(-4));

    private readonly RelojFijo _reloj = new(new DateTimeOffset(2027, 1, 18, 9, 5, 0, TimeSpan.FromHours(-4)));
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;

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

        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<BecaDbContext>().Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    [Fact]
    public async Task Beca_Renovada_Al_Iniciar_El_Periodo()
    {
        var pedro = await SembrarRenovadaAsync("2027-1");

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(Guid.NewGuid(), "2027-1", Marcado));
        var resultado = await EjecutarAsync();

        Assert.Equal(1, resultado.Activadas);
        Assert.Equal(1, resultado.Completados);
        await using var db = Db();
        Assert.Equal(EstadoBeca.Activa, await db.Becas.Where(b => b.Id == pedro).Select(b => b.Estado).SingleAsync());
        var decision = await db.RegistrosDecision.SingleAsync(r => r.Tipo == TipoDecision.ACTIVACION);
        Assert.Equal(pedro.ToString("D"), decision.Sujeto.Id);
        Assert.Equal("Renovada", decision.EstadoAnterior);
        Assert.Equal("Activa", decision.EstadoNuevo);
        Assert.Equal("Inicio del periodo 2027-1: la beca renovada vuelve a estar activa.", decision.Justificacion.Texto);
        var outbox = await db.OutboxMessages.SingleAsync(m => m.EventType == "BecaActivada.v1");
        Assert.Contains(pedro.ToString(), outbox.PayloadJson);
        Assert.Contains("2027-1", outbox.PayloadJson);
        var inicio = await db.IniciosPeriodo.SingleAsync();
        Assert.Equal(Marcado.ToUniversalTime(), inicio.MarcadoEnUtc.ToUniversalTime());
        Assert.NotNull(inicio.CompletadoUtc);
    }

    [Fact]
    public async Task El_Mismo_Mensaje_Dos_Veces_Deja_Un_Solo_Inicio()
    {
        var eventId = Guid.NewGuid();

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await ProcesarAsync(eventId, "2027-1", Marcado));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await ProcesarAsync(eventId, "2027-1", Marcado));

        await using var db = Db();
        Assert.Single(await db.IniciosPeriodo.ToListAsync());
        Assert.Single(await db.InboxMessages.Where(m => m.ConsumerName == ProcesadorInicioPeriodo.NombreConsumidor).ToListAsync());
    }

    [Fact]
    public async Task Marcar_Otra_Vez_El_Mismo_Periodo_Actual()
    {
        await SembrarRenovadaAsync("2027-1");
        await ProcesarAsync(Guid.NewGuid(), "2027-1", Marcado);
        await EjecutarAsync();

        // S2 vuelve a avisar del mismo periodo actual (otro EventId).
        await ProcesarAsync(Guid.NewGuid(), "2027-1", Marcado.AddMinutes(10));
        var segunda = await EjecutarAsync();

        Assert.Equal(0, segunda.Activadas);
        await using var db = Db();
        Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.ACTIVACION).ToListAsync());
        Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "BecaActivada.v1").ToListAsync());
    }

    [Fact]
    public async Task Renovacion_En_Curso_No_Se_Interrumpe()
    {
        var carlos = await SembrarConSolicitudPendienteAsync();

        await ProcesarAsync(Guid.NewGuid(), "2027-1", Marcado);
        var resultado = await EjecutarAsync();

        Assert.Equal(0, resultado.Activadas);
        await using var db = Db();
        Assert.Equal(EstadoBeca.Activa, await db.Becas.Where(b => b.Id == carlos).Select(b => b.Estado).SingleAsync());
        Assert.True(await db.SolicitudesRenovacion.AnyAsync(s => s.Estado == EstadoSolicitudRenovacion.Pendiente));
        Assert.Empty(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.ACTIVACION).ToListAsync());
    }

    [Fact]
    public async Task Dos_Cambios_De_Periodo_Actual_Casi_Simultaneos()
    {
        var pedro = await SembrarRenovadaAsync("2026-2");
        var marta = await SembrarRenovadaAsync("2027-1");

        await ProcesarAsync(Guid.NewGuid(), "2026-2", Marcado);
        await ProcesarAsync(Guid.NewGuid(), "2027-1", Marcado.AddSeconds(2));
        var resultado = await EjecutarAsync();

        Assert.Equal(1, resultado.Activadas);
        Assert.Equal(1, resultado.Reemplazados);
        await using var db = Db();
        Assert.Equal(EstadoBeca.Renovada, await db.Becas.Where(b => b.Id == pedro).Select(b => b.Estado).SingleAsync());
        Assert.Equal(EstadoBeca.Activa, await db.Becas.Where(b => b.Id == marta).Select(b => b.Estado).SingleAsync());
    }

    private async Task<Guid> SembrarRenovadaAsync(string periodoRenovado)
    {
        await using var db = Db();
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), Ingenieria, Guid.NewGuid(), EstadoBeca.Renovada, Alcance.Completo, ModalidadPago.Mensual,
            [
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-1"), new Dinero(1200m, "USD"), OrigenTramo.Oferta),
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(periodoRenovado), new Dinero(1200m, "USD"), OrigenTramo.Renovacion)
            ]);
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<Guid> SembrarConSolicitudPendienteAsync()
    {
        await using var db = Db();
        var ventana = VentanaRenovacion.Definir(
            Guid.NewGuid(), Ingenieria, new CodigoPeriodo("2027-1"), new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 30), Coordinador,
            new DateTimeOffset(2027, 1, 4, 10, 0, 0, TimeSpan.FromHours(-4)));
        db.VentanasRenovacion.Add(ventana);
        var personaId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(), personaId, Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
        beca.SolicitarRenovacion(
            Guid.NewGuid(), ventana, beca.CalcularCompromisoRenovacion(4), null, Guid.NewGuid(), personaId,
            new DateTimeOffset(2027, 1, 10, 10, 0, 0, TimeSpan.FromHours(-4)));
        beca.LimpiarEventos();
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<ResultadoConsumoEvento> ProcesarAsync(Guid eventId, string periodo, DateTimeOffset ocurrido)
    {
        var sobre = JsonSerializer.Serialize(new
        {
            eventId,
            eventType = ProcesadorInicioPeriodo.EventoPeriodoMarcadoActual,
            schemaVersion = 1,
            aggregateId = Guid.NewGuid(),
            occurredAtUtc = ocurrido.ToUniversalTime(),
            producer = "S2",
            correlationId = Guid.NewGuid(),
            causationId = Guid.NewGuid(),
            payload = new { calendarioId = Guid.NewGuid(), codigoPeriodo = periodo, codigoPeriodoAnterior = (string?)null }
        });

        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ProcesadorInicioPeriodo>()
            .ProcesarEventoAsync(eventId, ProcesadorInicioPeriodo.EventoPeriodoMarcadoActual, sobre);
    }

    private async Task<ResultadoInicioPeriodo> EjecutarAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ProcesarInicioPeriodoJob>().EjecutarAsync();
    }

    private BecaDbContext Db() =>
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private sealed class RelojFijo(DateTimeOffset actual) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => actual.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
