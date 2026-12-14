using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas de persistencia EF Core, conservación de desembolsos no editables, transiciones DDD-09 y concurrencia optimista (RF-19).
/// </summary>
public sealed class PersistenciaCalendarioDesembolsosTests : IAsyncLifetime
{
    private static readonly Guid ProgramaArte = Guid.Parse("eeeeeeee-1111-1111-1111-111111111111");
    private static readonly Guid UniversidadUcab = Guid.Parse("ffffffff-2222-2222-2222-222222222222");
    private static readonly Guid BecarioId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid FinanzasId = Guid.Parse("99999999-8888-7777-6666-555555555555");
    private static readonly DateTimeOffset Ahora = new(2026, 9, 15, 10, 0, 0, TimeSpan.FromHours(-4));

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasPersonas.Add(new ReferenciaPersona(BecarioId, "V-20111222", "Luis Pérez"));
        db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(UniversidadUcab, "UCAB"));
        db.ReferenciasProgramas.Add(new ReferenciaPrograma(
            ProgramaArte,
            "Becas Arte",
            Alcance.Completo,
            ModalidadPago.Mensual,
            montoPorPeriodo: 1800m));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private async Task<Guid> SembrarBecaActivaAsync(IEnumerable<Desembolso>? desembolsos = null)
    {
        var beca = new Beca(
            Guid.NewGuid(),
            BecarioId,
            ProgramaArte,
            Guid.NewGuid(),
            EstadoBeca.Activa,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1800m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            desembolsos: desembolsos);

        await using var db = CrearContexto();
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    [Fact]
    public async Task GuardarYEditarCalendario_ReemplazaSoloProgramadosYConservaPagadoConIncidenciaYCancelado()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pagado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 5), new Dinero(600m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Pagado);
        var conIncidencia = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 15), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.ConIncidencia);
        var cancelado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 20), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Cancelado);
        var programadoPrevio = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 10, 5), new Dinero(900m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);

        var becaId = await SembrarBecaActivaAsync([pagado, conIncidencia, cancelado, programadoPrevio]);

        // Editar en un segundo DbContext distinto al de siembra.
        await using (var db = CrearContexto())
        {
            var handler = new DefinirCalendarioDesembolsosHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaReferenciasCalendarioEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));

            var dto = await handler.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(FinanzasId, "FINANZAS"),
                    becaId,
                    "2026-2",
                    VersionEsperada: 0,
                    [
                        new EntradaDesembolsoDto(new DateOnly(2026, 10, 10), 450m),
                        new EntradaDesembolsoDto(new DateOnly(2026, 11, 10), 450m)
                    ]),
                CancellationToken.None);

            Assert.Equal(1, dto.Version);
            Assert.Equal(5, dto.Desembolsos.Count);
        }

        await using (var db = CrearContexto())
        {
            var becaRecargada = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.Equal(1, becaRecargada.Version);
            Assert.Equal(5, becaRecargada.Desembolsos.Count);
            Assert.Contains(becaRecargada.Desembolsos, d => d.Id == pagado.Id && d.Estado == EstadoDesembolso.Pagado);
            Assert.Contains(becaRecargada.Desembolsos, d => d.Id == conIncidencia.Id && d.Estado == EstadoDesembolso.ConIncidencia);
            Assert.Contains(becaRecargada.Desembolsos, d => d.Id == cancelado.Id && d.Estado == EstadoDesembolso.Cancelado);
            Assert.DoesNotContain(becaRecargada.Desembolsos, d => d.Id == programadoPrevio.Id);
            Assert.Equal(2, becaRecargada.Desembolsos.Count(d => d.Estado == EstadoDesembolso.Programado));
        }
    }

    [Fact]
    public async Task TransicionesSuspenderReanudarYRevocar_PersistenEstadosDeDesembolsoEnBd()
    {
        var becaId = await SembrarBecaActivaAsync();

        await using (var db = CrearContexto())
        {
            var definir = new DefinirCalendarioDesembolsosHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaReferenciasCalendarioEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));

            await definir.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(FinanzasId, "FINANZAS"),
                    becaId,
                    "2026-2",
                    0,
                    [
                        new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), 600m),
                        new EntradaDesembolsoDto(new DateOnly(2026, 12, 1), 600m)
                    ]),
                CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var suspender = new SuspenderBecaHandler(
                new BecaRepositoryEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));

            await suspender.Handle(
                new SuspenderBecaCommand(
                    new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaArte]),
                    becaId,
                    "Documento pendiente",
                    "Entregar documento",
                    new DateOnly(2026, 11, 15),
                    Indefinida: false),
                CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var beca = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.Equal(EstadoDesembolso.Aplazado, beca.Desembolsos.Single(d => d.FechaPrevista == new DateOnly(2026, 10, 1)).Estado);
            Assert.Equal(EstadoDesembolso.Programado, beca.Desembolsos.Single(d => d.FechaPrevista == new DateOnly(2026, 12, 1)).Estado);
        }

        await using (var db = CrearContexto())
        {
            var reanudar = new ReanudarBecaHandler(
                new BecaRepositoryEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora.AddDays(5)));

            await reanudar.Handle(
                new ReanudarBecaCommand(
                    new ActorActual(Guid.NewGuid(), "COORDINADOR", [ProgramaArte]),
                    becaId,
                    "Documento validado"),
                CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var beca = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.All(beca.Desembolsos, d => Assert.Equal(EstadoDesembolso.Programado, d.Estado));

            beca.Revocar("Incumplimiento grave confirmado", incumplimientoGrave: true, Ahora.AddDays(10).ToUniversalTime());
            await new UnidadTrabajoBecasEfCore(db).ConfirmarAsync([], CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var beca = (await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId))!;
            Assert.All(beca.Desembolsos, d => Assert.Equal(EstadoDesembolso.Cancelado, d.Estado));
        }
    }

    [Fact]
    public async Task EdicionConcurrenteEntreDosDbContext_UnoGanaYOtroFallaConConcurrenciaCalendario()
    {
        var becaId = await SembrarBecaActivaAsync();

        await using var dbA = CrearContexto();
        await using var dbB = CrearContexto();

        var handlerA = new DefinirCalendarioDesembolsosHandler(
            new BecaRepositoryEfCore(dbA),
            new ConsultaReferenciasCalendarioEfCore(dbA),
            new UnidadTrabajoBecasEfCore(dbA),
            new RelojFijoIntegracion(Ahora));

        var handlerB = new DefinirCalendarioDesembolsosHandler(
            new BecaRepositoryEfCore(dbB),
            new ConsultaReferenciasCalendarioEfCore(dbB),
            new UnidadTrabajoBecasEfCore(dbB),
            new RelojFijoIntegracion(Ahora.AddSeconds(1)));

        // Ambos cargan versión 0; si ejecutamos en paralelo o con VersionEsperada=null cuando dbB ya leyó la versión 0:
        var becaBPrevia = (await new BecaRepositoryEfCore(dbB).ObtenerPorIdAsync(becaId))!;
        Assert.Equal(0, becaBPrevia.Version);

        var okA = await handlerA.Handle(
            new DefinirCalendarioDesembolsosCommand(
                new ActorActual(FinanzasId, "FINANZAS"),
                becaId,
                "2026-2",
                VersionEsperada: 0,
                [new EntradaDesembolsoDto(new DateOnly(2026, 10, 1), 1800m)]),
            CancellationToken.None);
        Assert.Equal(1, okA.Version);

        // dbB tenía rastreada la versión 0 en memoria; al confirmar contra BD la versión ya es 1.
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handlerB.Handle(
                new DefinirCalendarioDesembolsosCommand(
                    new ActorActual(Guid.NewGuid(), "FINANZAS"),
                    becaId,
                    "2026-2",
                    VersionEsperada: null,
                    [new EntradaDesembolsoDto(new DateOnly(2026, 11, 1), 900m)]),
                CancellationToken.None));

        Assert.Equal("CONCURRENCIA_CALENDARIO", ex.Codigo);
    }
}
