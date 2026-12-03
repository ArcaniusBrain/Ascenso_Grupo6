using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Application.Ofertas;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.S4.Becas.Domain.Ofertas;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas de persistencia y concurrencia EF Core (SQLite) para Oferta, BeneficiosPersona, Beca y RF-35 (RF-16).
/// </summary>
public sealed class PersistenciaOfertasTests : IAsyncLifetime
{
    private static readonly Guid ProgramaIngenieria = Guid.Parse("11111111-aaaa-1111-1111-111111111111");
    private static readonly Guid ProgramaSalud = Guid.Parse("22222222-bbbb-2222-2222-222222222222");
    private static readonly Guid Universidad = Guid.Parse("33333333-cccc-3333-3333-333333333333");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4));

    private string _archivoDb = null!;
    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _archivoDb = Path.Combine(Path.GetTempPath(), $"ascenso-s4-ofertas-{Guid.NewGuid():N}.db");
        _conexion = new SqliteConnection($"Data Source={_archivoDb}");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasProgramas.AddRange(
            new ReferenciaPrograma(ProgramaIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual),
            new ReferenciaPrograma(ProgramaSalud, "Becas Salud", Alcance.Completo, ModalidadPago.DirectoUniversidad));
        db.CostosMatriculaVigentes.Add(
            new ReferenciaCostoMatricula(Universidad, "2026-2", 2500m, "USD", Ahora));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _conexion.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_archivoDb))
        {
            File.Delete(_archivoDb);
        }
    }

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite($"Data Source={_archivoDb}")
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(ahora);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private static AceptarOfertaHandler CrearAceptarHandler(BecaDbContext db) =>
        new(
            new OfertaRepositoryEfCore(db),
            new BeneficiosPersonaRepositoryEfCore(db),
            new ReferenciaProgramaOfertaEfCore(db),
            new ConsultaCostoMatriculaEfCore(db),
            new ConsultaEstadoPostulacionPorDefecto(),
            new BecaPorOfertaRepositoryEfCore(db),
            new UnidadTrabajoOfertasEfCore(db),
            new RelojFijo(Ahora));

    private static RechazarOfertaHandler CrearRechazarHandler(BecaDbContext db) =>
        new(
            new OfertaRepositoryEfCore(db),
            new UnidadTrabajoOfertasEfCore(db),
            new RelojFijo(Ahora));

    private async Task<Oferta> SembrarOfertaAsync(Guid postulanteId, Guid programaId, bool exigeCompromiso = true)
    {
        var oferta = new Oferta(
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            4,
            exigeCompromiso,
            new CondicionesPermanencia(15.0m, 20, "Notas y constancia"),
            new FechaLimite(new DateOnly(2026, 10, 15)),
            "firebase://ofertas/carta.pdf");

        await using var db = CrearContexto();
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync();
        return oferta;
    }

    [Fact]
    public async Task HU16_1_E1_E11_AceptarConCompromiso_GuardaOfertaBeneficioBecaRegistroDecisionYOutbox()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria, exigeCompromiso: true);
        var operationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var res = await CrearAceptarHandler(db).Handle(
                new AceptarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, operationId),
                CancellationToken.None);

            Assert.Equal("Aceptada", res.Estado);
            Assert.Equal("Otorgada", res.EstadoBeca);
        }

        await using (var db = CrearContexto())
        {
            var ofertaDb = await db.Ofertas.FirstAsync(o => o.Id == oferta.Id);
            Assert.Equal(EstadoOferta.Aceptada, ofertaDb.Estado);
            Assert.Equal(1, ofertaDb.Version);

            var beneficiosDb = await db.BeneficiosPersonas.Include(b => b.Beneficios).FirstAsync(b => b.PostulanteId == postulanteId);
            var beneficio = Assert.Single(beneficiosDb.Beneficios);
            Assert.True(beneficio.CuentaComoActiva);

            var becaDb = await db.Becas.Include(b => b.Tramos).FirstAsync(b => b.OfertaId == oferta.Id);
            Assert.Equal(EstadoBeca.Otorgada, becaDb.Estado);
            Assert.Single(becaDb.Tramos);

            var decision = await db.RegistrosDecision.FirstAsync(r => r.CorrelationId == operationId);
            Assert.Equal(TipoDecision.OFERTA_ACEPTADA, decision.Tipo);
            Assert.Equal(postulanteId, decision.PropietarioUsuarioId);

            Assert.Contains(await db.OutboxMessages.ToListAsync(), m => m.EventType == "OfertaAceptada.v1");

            // Inmutabilidad append-only RF-35.
            db.RegistrosDecision.Remove(decision);
            await Assert.ThrowsAsync<ExcepcionInmutabilidadRegistro>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task HU16_1_E2_E7_AceptarSinCompromisoEIdempotencia_ActivaBecaYNoDuplicaPorOperationId()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, ProgramaSalud, exigeCompromiso: false);
        var operationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var res = await CrearAceptarHandler(db).Handle(
                new AceptarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, operationId),
                CancellationToken.None);

            Assert.Equal("Activa", res.EstadoBeca);
        }

        // Reintento idempotente con el mismo operationId.
        await using (var db = CrearContexto())
        {
            var res = await CrearAceptarHandler(db).Handle(
                new AceptarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, operationId),
                CancellationToken.None);

            Assert.Equal("Activa", res.EstadoBeca);
        }

        await using (var db = CrearContexto())
        {
            Assert.Equal(1, await db.Becas.CountAsync(b => b.OfertaId == oferta.Id));
            var eventos = await db.OutboxMessages.Select(m => m.EventType).ToListAsync();
            Assert.Contains("OfertaAceptada.v1", eventos);
            Assert.Contains("BecaActivada.v1", eventos);
            Assert.Contains(
                await db.RegistrosDecision.ToListAsync(),
                r => r.Tipo == TipoDecision.ACTIVACION && r.CorrelationId == operationId);
        }
    }

    [Fact]
    public async Task HU16_1_E10_ContencionConcurrenteEntreDosDbContext_SoloUnaAceptacionGana()
    {
        var postulanteId = Guid.NewGuid();
        var oferta1 = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria);
        var oferta2 = await SembrarOfertaAsync(postulanteId, ProgramaSalud);

        // Sembramos BeneficiosPersona inicial para que ambos contextos compitan por la misma Version (ADR-16).
        await using (var dbSeed = CrearContexto())
        {
            dbSeed.BeneficiosPersonas.Add(new BeneficiosPersona(Guid.NewGuid(), postulanteId));
            await dbSeed.SaveChangesAsync();
        }

        await using var db1 = CrearContexto();
        await using var db2 = CrearContexto();

        // Ambos cargan el estado inicial antes de que cualquiera confirme.
        var o1 = await db1.Ofertas.FirstAsync(o => o.Id == oferta1.Id);
        var b1 = await db1.BeneficiosPersonas.Include(x => x.Beneficios).FirstAsync(x => x.PostulanteId == postulanteId);
        var o2 = await db2.Ofertas.FirstAsync(o => o.Id == oferta2.Id);
        var b2 = await db2.BeneficiosPersonas.Include(x => x.Beneficios).FirstAsync(x => x.PostulanteId == postulanteId);

        var servicio = new ServicioAceptacionOferta();
        var becaId1 = Guid.NewGuid();
        var becaId2 = Guid.NewGuid();
        servicio.Aceptar(o1, b1, Alcance.Completo, new Dinero(3000m, "USD"), Ahora, becaId1);
        servicio.Aceptar(o2, b2, Alcance.Completo, new Dinero(3000m, "USD"), Ahora, becaId2);

        // El primero confirma en BD e incrementa Version de BeneficiosPersona.
        await new UnidadTrabajoOfertasEfCore(db1).ConfirmarDecisionAsync(
            RegistroDecision.Crear(
                TipoDecision.OFERTA_ACEPTADA,
                SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, o1.PostulacionId),
                ActorDecision.Usuario(postulanteId, "POSTULANTE"),
                Ahora,
                "Aceptación 1",
                "S4",
                Guid.NewGuid()),
            [],
            CancellationToken.None);

        // El segundo choca por control optimista sobre BeneficiosPersona.
        await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() =>
            new UnidadTrabajoOfertasEfCore(db2).ConfirmarDecisionAsync(
                RegistroDecision.Crear(
                    TipoDecision.OFERTA_ACEPTADA,
                    SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, o2.PostulacionId),
                    ActorDecision.Usuario(postulanteId, "POSTULANTE"),
                    Ahora,
                    "Aceptación 2",
                    "S4",
                    Guid.NewGuid()),
                [],
                CancellationToken.None));

        await using var dbCheck = CrearContexto();
        Assert.Equal(EstadoOferta.Aceptada, (await dbCheck.Ofertas.FirstAsync(o => o.Id == oferta1.Id)).Estado);
        Assert.Equal(EstadoOferta.Pendiente, (await dbCheck.Ofertas.FirstAsync(o => o.Id == oferta2.Id)).Estado);
        var beneficiosFinal = await dbCheck.BeneficiosPersonas.Include(x => x.Beneficios).FirstAsync(x => x.PostulanteId == postulanteId);
        Assert.Single(beneficiosFinal.Beneficios);
    }

    [Fact]
    public async Task HU16_2_E1_E7_RechazarPersisteOfertaRegistroDecisionYOutboxAtomicamente()
    {
        var postulanteId = Guid.NewGuid();
        var oferta = await SembrarOfertaAsync(postulanteId, ProgramaIngenieria);
        var correlationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var res = await CrearRechazarHandler(db).Handle(
                new RechazarOfertaCommand(new ActorActual(postulanteId, "POSTULANTE"), oferta.Id, "Elegí otra beca", correlationId),
                CancellationToken.None);

            Assert.Equal("Rechazada", res.Estado);
        }

        await using (var db = CrearContexto())
        {
            var ofertaDb = await db.Ofertas.FirstAsync(o => o.Id == oferta.Id);
            Assert.Equal(EstadoOferta.Rechazada, ofertaDb.Estado);
            Assert.Contains(
                await db.RegistrosDecision.ToListAsync(),
                r => r.Tipo == TipoDecision.OFERTA_RECHAZADA && r.CorrelationId == correlationId);
            Assert.Contains(
                await db.OutboxMessages.ToListAsync(),
                m => m.EventType == "OfertaRechazada.v1" && m.CorrelationId == correlationId);
        }
    }
}
