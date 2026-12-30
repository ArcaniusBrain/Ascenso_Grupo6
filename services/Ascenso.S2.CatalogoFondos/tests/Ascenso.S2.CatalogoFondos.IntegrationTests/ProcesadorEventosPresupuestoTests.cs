using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Infrastructure.Mensajeria;
using Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S2.CatalogoFondos.IntegrationTests;

public sealed class ProcesadorEventosPresupuestoTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset BaseUtc = new(2026, 12, 25, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task FlujoCompleto_CicloPublicado_OfertaAceptada_PagoConfirmado_BecaRevocada_ConEnvelopeEIdempotencia()
    {
        await using var ctx = CrearContextoSqlite();
        var (programa, presupuesto) = await CrearProgramaConFondosAsync(ctx.Db, aportes: 20_000m, cupo: 5);

        var procesador = CrearProcesador(ctx.Db);
        var cicloId = Guid.NewGuid();

        // 1. CicloPublicado.v1 -> registra cupo del ciclo
        var evCiclo = new CicloPublicadoV1(cicloId, programa.Id, "2026-2", 3, new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30));
        var resCiclo = await procesador.ProcesarEventoAsync(
            Guid.NewGuid(),
            ProcesadorEventosPresupuesto.EventoCicloPublicado,
            JsonSerializer.Serialize(evCiclo, JsonOptions));
        Assert.Equal(ResultadoConsumoEventoS2.PROCESADO, resCiclo);

        // Reservar una oferta en el ciclo
        var presupuestoCargado = await ctx.Db.PresupuestosPrograma
            .Include(p => p.CuposCiclo)
            .Include(p => p.Reservas)
            .SingleAsync(p => p.Id == presupuesto.Id);
        var reserva = presupuestoCargado.ReservarOferta(
            Guid.NewGuid(),
            cicloId,
            "2026-2",
            new Dinero(4_000m, "USD"),
            4,
            Guid.NewGuid(),
            BaseUtc);
        await ctx.Db.SaveChangesAsync();

        // 2. OfertaAceptada.v1 (dentro de IntegrationEventEnvelope) -> OfertasPendientes -> Otorgado
        var evAceptada = new OfertaAceptadaV1(
            Guid.NewGuid(), reserva.Id, reserva.PostulacionId!.Value, Guid.NewGuid(), programa.Id, cicloId, "2026-2", 4_000m, "USD");
        var sobreAceptada = Envolver(ProcesadorEventosPresupuesto.EventoOfertaAceptada, evAceptada);
        var jsonAceptada = JsonSerializer.Serialize(sobreAceptada, JsonOptions);

        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(sobreAceptada.EventId, sobreAceptada.EventType, jsonAceptada));
        Assert.Equal(
            ResultadoConsumoEventoS2.DUPLICADO_OMITIDO,
            await procesador.ProcesarEventoAsync(sobreAceptada.EventId, sobreAceptada.EventType, jsonAceptada));

        var trasAceptar = await ctx.Db.PresupuestosPrograma.AsNoTracking().SingleAsync(p => p.Id == presupuesto.Id);
        Assert.Equal(0m, trasAceptar.OfertasPendientes);
        Assert.Equal(4_000m, trasAceptar.Otorgado);
        Assert.Equal(1, trasAceptar.CuposOcupados);

        // 3. PagoConfirmado.v1 -> incrementa Desembolsado
        var evPago = new PagoConfirmadoV1(Guid.NewGuid(), programa.Id, Guid.NewGuid(), Guid.NewGuid(), 1_000m, "USD", "BECARIO", new DateOnly(2026, 10, 15), "2026-2");
        var sobrePago = Envolver(ProcesadorEventosPresupuesto.EventoPagoConfirmado, evPago);
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(sobrePago.EventId, sobrePago.EventType, JsonSerializer.Serialize(sobrePago, JsonOptions)));

        var trasPago = await ctx.Db.PresupuestosPrograma.AsNoTracking().SingleAsync(p => p.Id == presupuesto.Id);
        Assert.Equal(1_000m, trasPago.Desembolsado);

        // 4. BecaRevocada.v1 -> libera monto no desembolsado + cupo y emite CupoLiberado.v1 al Outbox
        var becaId = Guid.NewGuid();
        var evRevocada = new BecaRevocadaV1(becaId, Guid.NewGuid(), programa.Id, 3_000m, "USD", "2026-2");
        var sobreRevocada = Envolver(ProcesadorEventosPresupuesto.EventoBecaRevocada, evRevocada);
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(sobreRevocada.EventId, sobreRevocada.EventType, JsonSerializer.Serialize(sobreRevocada, JsonOptions)));

        var trasRevocar = await ctx.Db.PresupuestosPrograma.AsNoTracking().SingleAsync(p => p.Id == presupuesto.Id);
        Assert.Equal(1_000m, trasRevocar.Otorgado);
        Assert.Equal(0, trasRevocar.CuposOcupados);
        Assert.Equal(19_000m, trasRevocar.MontoDisponible);

        var outboxCupo = await ctx.Db.OutboxMessages.SingleAsync(m => m.EventType == "CupoLiberado.v1");
        var payloadCupo = JsonSerializer.Deserialize<CupoLiberadoV1>(outboxCupo.PayloadJson, JsonOptions)!;
        Assert.Equal(programa.Id, payloadCupo.ProgramaId);
        Assert.Equal(becaId, payloadCupo.ReservaId);
        Assert.Equal("REVOCACION", payloadCupo.Motivo);
        Assert.Equal(3_000m, payloadCupo.MontoLiberado);
    }

    [Fact]
    public async Task OfertaRechazada_Y_OfertaExpirada_LiberanReservaYCupo_Idempotentemente()
    {
        await using var ctx = CrearContextoSqlite();
        var (programa, presupuesto) = await CrearProgramaConFondosAsync(ctx.Db, aportes: 20_000m, cupo: 5);
        var cicloId = Guid.NewGuid();

        var reserva1 = presupuesto.ReservarOferta(Guid.NewGuid(), cicloId, "2026-2", new Dinero(4_000m, "USD"), 4, Guid.NewGuid(), BaseUtc);
        var reserva2 = presupuesto.ReservarOferta(Guid.NewGuid(), cicloId, "2026-2", new Dinero(4_000m, "USD"), 4, Guid.NewGuid(), BaseUtc);
        await ctx.Db.SaveChangesAsync();

        var procesador = CrearProcesador(ctx.Db);

        var evRechazo = new OfertaRechazadaV1(Guid.NewGuid(), reserva1.Id, reserva1.PostulacionId!.Value, programa.Id, cicloId, 4_000m, "USD");
        var evExpirada = new OfertaExpiradaV1(Guid.NewGuid(), reserva2.Id, reserva2.PostulacionId!.Value, programa.Id, cicloId, 4_000m, "USD");

        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoOfertaRechazada, JsonSerializer.Serialize(evRechazo, JsonOptions)));
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoOfertaExpirada, JsonSerializer.Serialize(evExpirada, JsonOptions)));

        // Reintento con otro EventId sobre una reserva ya liberada -> no duplica CupoLiberado.v1
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoOfertaRechazada, JsonSerializer.Serialize(evRechazo, JsonOptions)));

        var final = await ctx.Db.PresupuestosPrograma.AsNoTracking().SingleAsync(p => p.Id == presupuesto.Id);
        Assert.Equal(0m, final.OfertasPendientes);
        Assert.Equal(0, final.CuposOcupados);
        Assert.Equal(20_000m, final.MontoDisponible);

        var eventosCupo = await ctx.Db.OutboxMessages.Where(m => m.EventType == "CupoLiberado.v1").ToListAsync();
        Assert.Equal(2, eventosCupo.Count);
    }

    [Fact]
    public async Task Renovaciones_Solicitada_Aprobada_Y_Rechazada_SincronizanReservaSoloCuandoHayReservaId()
    {
        await using var ctx = CrearContextoSqlite();
        var (programa, presupuesto) = await CrearProgramaConFondosAsync(ctx.Db, aportes: 15_000m, cupo: 5);

        var beca1 = Guid.NewGuid();
        var beca2 = Guid.NewGuid();
        var resRen1 = presupuesto.ReservarRenovacion(beca1, new CodigoPeriodo("2027-1"), new Dinero(1_500m, "USD"), Guid.NewGuid(), BaseUtc);
        var resRen2 = presupuesto.ReservarRenovacion(beca2, new CodigoPeriodo("2027-1"), new Dinero(1_500m, "USD"), Guid.NewGuid(), BaseUtc);
        await ctx.Db.SaveChangesAsync();

        var procesador = CrearProcesador(ctx.Db);
        var sol1 = Guid.NewGuid();
        var sol2 = Guid.NewGuid();

        // RenovacionSolicitada sin ReservaId (dentro de duración original R32) -> no falla ni altera reservas
        var evSinReserva = new RenovacionSolicitadaV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programa.Id, "2026-2", ReservaId: null, ExcedeDuracionOriginal: false, 1_000m, "USD");
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoRenovacionSolicitada, JsonSerializer.Serialize(evSinReserva, JsonOptions)));

        // RenovacionSolicitada con ReservaId -> vincula
        var evSol1 = new RenovacionSolicitadaV1(sol1, beca1, Guid.NewGuid(), programa.Id, "2027-1", resRen1.Id, ExcedeDuracionOriginal: true, 1_500m, "USD");
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoRenovacionSolicitada, JsonSerializer.Serialize(evSol1, JsonOptions)));

        // RenovacionAprobada -> RenovacionesPendientes -> Otorgado
        var evAprob1 = new RenovacionAprobadaV1(sol1, beca1, Guid.NewGuid(), programa.Id, "2027-1", resRen1.Id, ExcedeDuracionOriginal: true, 1_500m, "USD");
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoRenovacionAprobada, JsonSerializer.Serialize(evAprob1, JsonOptions)));

        // RenovacionRechazada -> libera reserva de renovación
        var evRech2 = new RenovacionRechazadaV1(sol2, beca2, Guid.NewGuid(), programa.Id, "2027-1", resRen2.Id, ExcedeDuracionOriginal: true, 1_500m, "USD");
        Assert.Equal(
            ResultadoConsumoEventoS2.PROCESADO,
            await procesador.ProcesarEventoAsync(Guid.NewGuid(), ProcesadorEventosPresupuesto.EventoRenovacionRechazada, JsonSerializer.Serialize(evRech2, JsonOptions)));

        var final = await ctx.Db.PresupuestosPrograma.Include(p => p.Reservas).AsNoTracking().SingleAsync(p => p.Id == presupuesto.Id);
        Assert.Equal(0m, final.RenovacionesPendientes);
        Assert.Equal(1_500m, final.Otorgado);
        Assert.Equal(13_500m, final.MontoDisponible);
        Assert.Equal(EstadoReservaPresupuesto.CONFIRMADA, final.Reservas.Single(r => r.Id == resRen1.Id).Estado);
        Assert.Equal(EstadoReservaPresupuesto.LIBERADA, final.Reservas.Single(r => r.Id == resRen2.Id).Estado);
    }

    private static ProcesadorEventosPresupuesto CrearProcesador(CatalogoFondosDbContext db) =>
        new(
            db,
            new ProgramaRepositoryEfCore(db),
            new PresupuestoProgramaRepositoryEfCore(db),
            new EscritorOutboxCatalogoEfCore(db),
            new EjecutorConcurrenciaPresupuestoEfCore(db),
            new RelojFijo(BaseUtc),
            NullLogger<ProcesadorEventosPresupuesto>.Instance);

    private static IntegrationEventEnvelope<T> Envolver<T>(string eventType, T payload)
        where T : notnull =>
        new(
            EventId: Guid.NewGuid(),
            EventType: eventType,
            SchemaVersion: 1,
            AggregateId: Guid.NewGuid(),
            OccurredAtUtc: BaseUtc,
            Producer: "s4-becas",
            CorrelationId: Guid.NewGuid(),
            CausationId: Guid.NewGuid(),
            Payload: payload);

    private static async Task<(Programa, PresupuestoPrograma)> CrearProgramaConFondosAsync(
        CatalogoFondosDbContext db,
        decimal aportes,
        int cupo)
    {
        var programa = Programa.Crear(
            "Beca Excelencia",
            new CodigoPeriodo("2026-2"),
            cupo,
            4,
            1_000m,
            "USD",
            ModalidadPago.SEMESTRAL,
            AlcancePrograma.COMPLETO,
            permiteAcumulacion: false,
            BaseUtc);
        var presupuesto = PresupuestoPrograma.Crear(programa.Id, cupo, "USD", BaseUtc);
        presupuesto.RegistrarAporte(new Dinero(aportes, "USD"), BaseUtc);

        db.Programas.Add(programa);
        db.PresupuestosPrograma.Add(presupuesto);
        await db.SaveChangesAsync();

        return (programa, presupuesto);
    }

    private static ContextoSqlite CrearContextoSqlite()
    {
        SQLitePCL.Batteries_V2.Init();
        var conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();

        var options = new DbContextOptionsBuilder<CatalogoFondosDbContext>()
            .UseSqlite(conexion)
            .Options;

        var db = new CatalogoFondosDbContext(options);
        db.Database.EnsureCreated();

        return new ContextoSqlite(conexion, db);
    }

    private sealed class ContextoSqlite(SqliteConnection conexion, CatalogoFondosDbContext db) : IAsyncDisposable
    {
        public CatalogoFondosDbContext Db { get; } = db;

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await conexion.DisposeAsync();
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; } = ahoraUtc;
        public DateTimeOffset AhoraCaracas => AhoraUtc.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
