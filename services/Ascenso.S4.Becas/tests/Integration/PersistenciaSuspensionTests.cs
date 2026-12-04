using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>Persistencia de suspensiones, decisión y Outbox con EF Core sobre SQLite (RF-21, ADR-12, ADR-13).</summary>
public sealed class PersistenciaSuspensionTests : IAsyncLifetime
{
    private static readonly Guid Programa = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4));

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

    private async Task<Guid> SembrarBecaActivaAsync()
    {
        await using var db = CrearContexto();
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), Programa, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    [Fact]
    public async Task GuardaYRecargaUnaBecaConSuSuspension()
    {
        var becaId = await SembrarBecaActivaAsync();

        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
            beca!.Suspender("Constancia de matrícula pendiente", "Entregar la constancia de matrícula", new DateOnly(2026, 11, 15), false, Ahora);
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);

            Assert.Equal(EstadoBeca.Suspendida, beca!.Estado);
            Assert.Equal(1, beca.Version);
            var suspension = Assert.Single(beca.Suspensiones);
            Assert.Same(suspension, beca.SuspensionVigente);
            Assert.Equal("Constancia de matrícula pendiente", suspension.Motivo.Texto);
            Assert.Equal("Entregar la constancia de matrícula", suspension.AccionRequerida);
            Assert.Equal(new DateOnly(2026, 11, 15), suspension.FechaRevision);
            Assert.Single(beca.Tramos);
        }
    }

    [Fact]
    public async Task HU21_1_E1_Suspender_EscribeBecaRegistroDecisionYOutboxEnLaMismaTransaccion()
    {
        var becaId = await SembrarBecaActivaAsync();

        await using (var db = CrearContexto())
        {
            var handler = new SuspenderBecaHandler(new BecaRepositoryEfCore(db), new UnidadTrabajoBecasEfCore(db), new RelojFijoIntegracion(Ahora));
            await handler.Handle(
                new SuspenderBecaCommand(
                    new ActorActual(Guid.NewGuid(), "COORDINADOR", [Programa]),
                    becaId,
                    "Constancia de matrícula pendiente",
                    "Entregar la constancia de matrícula",
                    new DateOnly(2026, 11, 15),
                    Indefinida: false),
                CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
            Assert.Equal(TipoDecision.SUSPENSION, registro.Tipo);
            Assert.Equal(becaId.ToString("D"), registro.Sujeto.Id);

            var tipos = (await db.OutboxMessages.ToListAsync()).Select(m => m.EventType).ToList();
            Assert.Contains("BecaSuspendida.v1", tipos);
            Assert.Contains("DecisionRegistradaV1", tipos);

            var mensaje = (await db.OutboxMessages.ToListAsync()).Single(m => m.EventType == "BecaSuspendida.v1");
            using var sobre = System.Text.Json.JsonDocument.Parse(mensaje.PayloadJson);
            Assert.Equal("S4", sobre.RootElement.GetProperty("producer").GetString());
            Assert.Equal(becaId, sobre.RootElement.GetProperty("aggregateId").GetGuid());
            var payload = sobre.RootElement.GetProperty("payload");
            Assert.Equal("Constancia de matrícula pendiente", payload.GetProperty("motivo").GetString());
            Assert.Equal("Entregar la constancia de matrícula", payload.GetProperty("accionRequerida").GetString());
            Assert.Equal("2026-11-15", payload.GetProperty("fechaRevision").GetString());
        }
    }

    [Fact]
    public async Task HU21_2_E6_ReanudacionesSimultaneas_SoloUnaSeRegistra()
    {
        var becaId = await SembrarBecaActivaAsync();
        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
            beca!.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2026, 11, 15), false, Ahora);
            await db.SaveChangesAsync();
        }

        var actor = new ActorActual(Guid.NewGuid(), "COORDINADOR", [Programa]);
        await using var dbA = CrearContexto();
        await using var dbB = CrearContexto();
        var repoA = new BecaRepositoryEfCore(dbA);
        var repoB = new BecaRepositoryEfCore(dbB);

        // Ambos coordinadores leyeron la beca Suspendida (misma versión) antes de confirmar.
        Assert.NotNull(await repoA.ObtenerPorIdAsync(becaId));
        Assert.NotNull(await repoB.ObtenerPorIdAsync(becaId));

        var reloj = new RelojFijoIntegracion(Ahora.AddDays(40));
        await new ReanudarBecaHandler(repoA, new UnidadTrabajoBecasEfCore(dbA), reloj)
            .Handle(new ReanudarBecaCommand(actor, becaId, "Constancia entregada"), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<Ascenso.SharedKernel.TiposBase.ExcepcionDeDominio>(() =>
            new ReanudarBecaHandler(repoB, new UnidadTrabajoBecasEfCore(dbB), reloj)
                .Handle(new ReanudarBecaCommand(actor, becaId, "Constancia entregada"), CancellationToken.None));

        Assert.Equal("BECA_NO_SUSPENDIDA", ex.Codigo);

        await using var verificacion = CrearContexto();
        Assert.Single(await verificacion.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REANUDACION).ToListAsync());
        var beca2 = await new BecaRepositoryEfCore(verificacion).ObtenerPorIdAsync(becaId);
        Assert.Equal(EstadoBeca.Activa, beca2!.Estado);
    }

    [Fact]
    public async Task HU21_3_ListaSoloSuspensionesConRevisionAlcanzadaYSinAviso()
    {
        var conRevision = await SembrarBecaActivaAsync();
        var indefinida = await SembrarBecaActivaAsync();
        var futura = await SembrarBecaActivaAsync();

        await using (var db = CrearContexto())
        {
            var repo = new BecaRepositoryEfCore(db);
            (await repo.ObtenerPorIdAsync(conRevision))!.Suspender("Motivo A", "Acción A", new DateOnly(2026, 11, 15), false, Ahora);
            (await repo.ObtenerPorIdAsync(indefinida))!.Suspender("Motivo B", "Acción B", null, true, Ahora);
            (await repo.ObtenerPorIdAsync(futura))!.Suspender("Motivo C", "Acción C", new DateOnly(2026, 12, 20), false, Ahora);
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var ids = await new BecaRepositoryEfCore(db).ListarIdsConRevisionAlcanzadaAsync(new DateOnly(2026, 11, 15));
            Assert.Equal([conRevision], ids);

            var job = new VigilarRevisionesSuspensionJob(
                new BecaRepositoryEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(new DateTimeOffset(2026, 11, 15, 1, 0, 0, TimeSpan.FromHours(-4))));
            Assert.Equal(1, await job.EjecutarAsync());
        }

        await using (var db = CrearContexto())
        {
            Assert.Empty(await new BecaRepositoryEfCore(db).ListarIdsConRevisionAlcanzadaAsync(new DateOnly(2026, 11, 16)));
            var aviso = Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "RevisionSuspensionAlcanzada.v1").ToListAsync());
            Assert.Contains(conRevision.ToString(), aviso.PayloadJson);
            Assert.Empty(await db.RegistrosDecision.ToListAsync());
        }
    }
}

internal sealed class RelojFijoIntegracion(DateTimeOffset ahora) : IRelojNegocio
{
    public DateTimeOffset AhoraUtc => ahora.ToUniversalTime();
    public DateTimeOffset AhoraCaracas => ahora.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
    public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
}
