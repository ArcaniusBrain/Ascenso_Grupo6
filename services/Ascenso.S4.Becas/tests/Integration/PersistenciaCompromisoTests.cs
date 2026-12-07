using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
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
/// Pruebas de persistencia, trazabilidad append-only RF-35 y contención concurrente para el compromiso del becario (RF-17, HU-17.2).
/// </summary>
public sealed class PersistenciaCompromisoTests : IAsyncLifetime
{
    private static readonly Guid ProgramaId = Guid.Parse("cccccccc-1111-1111-1111-111111111111");
    private static readonly Guid UniversidadId = Guid.Parse("dddddddd-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 5, 11, 30, 0, TimeSpan.FromHours(-4));

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasProgramas.Add(new ReferenciaPrograma(
            ProgramaId,
            "Becas Excelencia",
            Alcance.Completo,
            ModalidadPago.PorPeriodo,
            exigeCompromiso: true,
            tieneCondicionesPermanencia: true,
            promedioMinimo: "15.0",
            horasServicio: 20,
            reportesExigidos: "Notas y constancia",
            condicionesCompromiso: "Asistir a mentorías mensuales y completar 20 horas de servicio comunitario."));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private async Task<(Guid BecaId, Guid BecarioId)> SembrarBecaPendienteAsync()
    {
        var becarioId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(),
            becarioId,
            ProgramaId,
            Guid.NewGuid(),
            EstadoBeca.Otorgada,
            Alcance.Completo,
            ModalidadPago.PorPeriodo,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1500m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadId,
            exigeCompromiso: true);

        await using var db = CrearContexto();
        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return (beca.Id, becarioId);
    }

    [Fact]
    public async Task FirmarCompromiso_PersisteBecaActivadaRegistroDecisionYOutboxEnLaMismaTransaccion()
    {
        var (becaId, becarioId) = await SembrarBecaPendienteAsync();

        await using (var db = CrearContexto())
        {
            var handler = new FirmarCompromisoBecaHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaCompromisoProgramaEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));

            var resultado = await handler.Handle(
                new FirmarCompromisoBecaCommand(new ActorActual(becarioId, "BECARIO"), becaId),
                CancellationToken.None);

            Assert.Equal("Activa", resultado.EstadoBeca);
            Assert.Equal(1, resultado.Version);
        }

        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
            Assert.NotNull(beca);
            Assert.Equal(EstadoBeca.Activa, beca!.Estado);
            Assert.True(beca.ExigeCompromiso);
            Assert.False(beca.CompromisoPendiente);
            Assert.Equal(1, beca.Version);
            Assert.NotNull(beca.Compromiso);
            Assert.Equal("Asistir a mentorías mensuales y completar 20 horas de servicio comunitario.", beca.Compromiso!.Condiciones);
            Assert.Equal(Ahora.ToUniversalTime(), beca.Compromiso.FirmadoEnUtc);

            var registro = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.COMPROMISO_FIRMADO).ToListAsync());
            Assert.Equal(beca.Id.ToString("D"), registro.Sujeto.Id);
            Assert.Equal(becarioId, registro.PropietarioUsuarioId);
            Assert.Equal("Otorgada", registro.EstadoAnterior);
            Assert.Equal("Activa", registro.EstadoNuevo);

            var outbox = Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "BecaActivada.v1").ToListAsync());
            Assert.Contains(becaId.ToString("D"), outbox.PayloadJson);
            Assert.Contains(UniversidadId.ToString("D"), outbox.PayloadJson);
        }
    }

    [Fact]
    public async Task RegistroDecisionCompromiso_EsAppendOnlyNoPermiteEdicionNiBorradoRf35()
    {
        var (becaId, becarioId) = await SembrarBecaPendienteAsync();

        await using (var db = CrearContexto())
        {
            var handler = new FirmarCompromisoBecaHandler(
                new BecaRepositoryEfCore(db),
                new ConsultaCompromisoProgramaEfCore(db),
                new UnidadTrabajoBecasEfCore(db),
                new RelojFijoIntegracion(Ahora));
            await handler.Handle(new FirmarCompromisoBecaCommand(new ActorActual(becarioId, "BECARIO"), becaId), CancellationToken.None);
        }

        await using (var db = CrearContexto())
        {
            var registro = await db.RegistrosDecision.SingleAsync(r => r.Tipo == TipoDecision.COMPROMISO_FIRMADO);
            db.RegistrosDecision.Remove(registro);

            await Assert.ThrowsAsync<ExcepcionInmutabilidadRegistro>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task FirmarCompromisoConcurrente_EntreDosContextos_UnoGanaYOtroFallaPorConcurrencia()
    {
        var (becaId, becarioId) = await SembrarBecaPendienteAsync();

        await using var dbA = CrearContexto();
        await using var dbB = CrearContexto();

        var becaA = (await new BecaRepositoryEfCore(dbA).ObtenerPorIdAsync(becaId))!;
        var becaB = (await new BecaRepositoryEfCore(dbB).ObtenerPorIdAsync(becaId))!;
        var uowA = new UnidadTrabajoBecasEfCore(dbA);
        var uowB = new UnidadTrabajoBecasEfCore(dbB);

        becaA.FirmarCompromiso("Condiciones pactadas", Ahora.ToUniversalTime());
        await uowA.ConfirmarAsync([], CancellationToken.None);

        becaB.FirmarCompromiso("Condiciones pactadas", Ahora.AddSeconds(1).ToUniversalTime());
        var ex = await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() =>
            uowB.ConfirmarAsync([], CancellationToken.None));

        Assert.Equal("CONCURRENCIA_BECA", ex.Codigo);
    }
}
