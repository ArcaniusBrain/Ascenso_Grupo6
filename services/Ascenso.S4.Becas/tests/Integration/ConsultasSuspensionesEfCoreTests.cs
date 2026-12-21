using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Bandeja de suspensiones del coordinador (HU-21.3, mostrar-gestion-estado-beca D7) sobre SQLite, con el mismo molde
/// que <see cref="PersistenciaPausaTests"/>: solo suspensiones abiertas de becas Suspendida de los programas pedidos,
/// la marca de revisión alcanzada en UTC-4 y los nombres desde las proyecciones locales.
/// </summary>
public sealed class ConsultasSuspensionesEfCoreTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Arte = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4));
    private static readonly DateOnly Revision = new(2026, 11, 15);

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();
        db.ReferenciasProgramas.AddRange(
            new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo),
            new ReferenciaPrograma(Arte, "Becas Arte", Alcance.Parcial));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    private async Task<Guid> SembrarBecaActivaAsync(Guid programaId, string? nombre = null, string? cedula = null)
    {
        await using var db = CrearContexto();
        var postulante = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(), postulante, programaId, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        if (nombre is not null)
        {
            db.ReferenciasPersonas.Add(new ReferenciaPersona(postulante, cedula ?? "V-10000002", nombre));
        }

        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<Guid> SembrarSuspendidaAsync(Guid programaId, DateOnly? revision, string? nombre = null, string? cedula = null)
    {
        var becaId = await SembrarBecaActivaAsync(programaId, nombre, cedula);
        await using var db = CrearContexto();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
        beca!.Suspender(
            "Constancia de matrícula pendiente", "Entregar la constancia de matrícula", revision, revision is null, Ahora);
        await db.SaveChangesAsync();
        return becaId;
    }

    private async Task<IReadOnlyList<SuspensionVigenteProgramaDto>> ListarAsync(DateOnly hoy, params Guid[] programas)
    {
        await using var db = CrearContexto();
        return await new ConsultasSuspensionesEfCore(db).ListarSuspensionesVigentesAsync(programas, hoy);
    }

    [Fact]
    public async Task HU21_3_E4_E6_SoloSuspensionesAbiertasDeBecasSuspendidaDeLosProgramasPedidos()
    {
        var pedro = await SembrarSuspendidaAsync(Ingenieria, Revision, "Pedro Pérez", "V-10000002");
        await SembrarSuspendidaAsync(Arte, Revision);
        await SembrarBecaActivaAsync(Ingenieria);

        // Una beca reanudada antes de la fecha no aparece (HU-21.3 E4).
        var reanudada = await SembrarSuspendidaAsync(Ingenieria, Revision);
        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(reanudada);
            beca!.Reanudar("Constancia entregada el 10/11/2026", Ahora.AddDays(40));
            await db.SaveChangesAsync();
        }

        // Una pausa no es una suspensión de RF-21: la lista el bloque de pausas.
        await using (var db = CrearContexto())
        {
            var postulante = Guid.NewGuid();
            db.Becas.Add(new Beca(
                Guid.NewGuid(), postulante, Ingenieria, Guid.NewGuid(), EstadoBeca.Suspendida, Alcance.Completo, ModalidadPago.Mensual,
                [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
                [new Suspension(Guid.NewGuid(), TipoSuspension.Pausa, new Justificacion("Pausa"), null, new DateOnly(2027, 3, 1), Ahora)]));
            await db.SaveChangesAsync();
        }

        var lista = await ListarAsync(new DateOnly(2026, 11, 15), Ingenieria);

        var unica = Assert.Single(lista);
        Assert.Equal(pedro, unica.BecaId);
        Assert.Equal(Ingenieria, unica.ProgramaId);
        Assert.Equal("Becas Ingeniería", unica.NombrePrograma);
        Assert.Equal("Pedro Pérez", unica.NombreBecario);
        Assert.Equal("V-10000002", unica.Cedula);
        Assert.Equal("Constancia de matrícula pendiente", unica.Motivo);
        Assert.Equal("Entregar la constancia de matrícula", unica.AccionRequerida);
        Assert.Equal(Revision, unica.FechaRevision);
        Assert.False(unica.Indefinida);
        Assert.Null(unica.AvisoRevisionEnviadoUtc);
    }

    [Fact]
    public async Task HU21_3_E1_E5_LaRevisionSeAlcanzaElDiaDeLaFechaEnUtcMenos4()
    {
        await SembrarSuspendidaAsync(Ingenieria, Revision);

        Assert.False(Assert.Single(await ListarAsync(new DateOnly(2026, 11, 14), Ingenieria)).RevisionAlcanzada);
        Assert.True(Assert.Single(await ListarAsync(new DateOnly(2026, 11, 15), Ingenieria)).RevisionAlcanzada);
        Assert.True(Assert.Single(await ListarAsync(new DateOnly(2026, 12, 1), Ingenieria)).RevisionAlcanzada);
    }

    [Fact]
    public async Task HU21_3_E3_SuspensionIndefinida_NuncaAlcanzaLaRevision()
    {
        await SembrarSuspendidaAsync(Ingenieria, null);

        var indefinida = Assert.Single(await ListarAsync(new DateOnly(2027, 6, 1), Ingenieria));

        Assert.True(indefinida.Indefinida);
        Assert.Null(indefinida.FechaRevision);
        Assert.False(indefinida.RevisionAlcanzada);
    }

    [Fact]
    public async Task SinProyeccionesLocales_LosNombresQuedanNulos()
    {
        await using (var db = CrearContexto())
        {
            db.ReferenciasProgramas.RemoveRange(db.ReferenciasProgramas);
            await db.SaveChangesAsync();
        }

        await SembrarSuspendidaAsync(Ingenieria, Revision);

        var fila = Assert.Single(await ListarAsync(Revision, Ingenieria));
        Assert.Null(fila.NombrePrograma);
        Assert.Null(fila.NombreBecario);
        Assert.Null(fila.Cedula);
    }

    [Fact]
    public async Task VariosProgramas_ListaLosDeTodosLosPedidos()
    {
        await SembrarSuspendidaAsync(Ingenieria, Revision);
        await SembrarSuspendidaAsync(Arte, null);

        var lista = await ListarAsync(Revision, Ingenieria, Arte);

        Assert.Equal(2, lista.Count);
        Assert.Contains(lista, f => f.NombrePrograma == "Becas Arte" && f.Indefinida);
    }
}
