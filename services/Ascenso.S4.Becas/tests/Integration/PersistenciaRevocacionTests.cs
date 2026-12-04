using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>Revocación con EF Core sobre SQLite: transacción, Outbox e idempotencia por operationId (RF-22).</summary>
public sealed class PersistenciaRevocacionTests : IAsyncLifetime
{
    private static readonly Guid Programa = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Ahora = new(2026, 11, 20, 9, 0, 0, TimeSpan.FromHours(-4));

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private async Task<Guid> SembrarAsync(EstadoBeca estado)
    {
        await using var db = CrearContexto();
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), Programa, Guid.NewGuid(), estado, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(2000m, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<OperacionBecaConfirmada> RevocarAsync(Guid becaId, Guid operationId)
    {
        await using var db = CrearContexto();
        var handler = new RevocarBecaHandler(
            new BecaRepositoryEfCore(db), new ValidadorOtpAceptaTodo(), new UnidadTrabajoBecasEfCore(db), new RelojFijoIntegracion(Ahora));
        return await handler.Handle(
            new RevocarBecaCommand(
                new ActorActual(Guid.NewGuid(), "COORDINADOR", [Programa]),
                becaId, "Retiro de la universidad", false, Guid.NewGuid(), "123456", operationId),
            CancellationToken.None);
    }

    [Fact]
    public async Task MismoOperationId_UnSoloRegistroDecisionYUnSoloEvento()
    {
        var becaId = await SembrarAsync(EstadoBeca.Suspendida);
        var operationId = Guid.NewGuid();

        var primera = await RevocarAsync(becaId, operationId);
        var segunda = await RevocarAsync(becaId, operationId);

        Assert.Equal(primera, segunda);
        await using var db = CrearContexto();
        var revocaciones = await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REVOCACION).ToListAsync();
        Assert.Equal(operationId, Assert.Single(revocaciones).CorrelationId);
        Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "BecaRevocada.v1").ToListAsync());
        Assert.Equal(EstadoBeca.Revocada, (await db.Becas.SingleAsync(b => b.Id == becaId)).Estado);
    }

    [Fact]
    public async Task HU22_2_E4_DosBecasDelMismoPrograma_DosEventosSinPerdidaNiDuplicado()
    {
        var primera = await SembrarAsync(EstadoBeca.Inactiva);
        var segunda = await SembrarAsync(EstadoBeca.Suspendida);

        await RevocarAsync(primera, Guid.NewGuid());
        await RevocarAsync(segunda, Guid.NewGuid());

        await using var db = CrearContexto();
        var eventos = await db.OutboxMessages.Where(m => m.EventType == "BecaRevocada.v1").ToListAsync();
        Assert.Equal(2, eventos.Count);
        Assert.Contains(eventos, e => e.PayloadJson.Contains(primera.ToString()));
        Assert.Contains(eventos, e => e.PayloadJson.Contains(segunda.ToString()));
        Assert.All(eventos, e => Assert.Contains("\"montoNoDesembolsado\":2000", e.PayloadJson));
    }

    private sealed class ValidadorOtpAceptaTodo : IValidadorOtp
    {
        public Task ValidarYConsumirAsync(Guid usuarioId, TipoOperacionSensible operacion, Guid recursoId, Guid challengeId, string codigo, Guid operationId, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
