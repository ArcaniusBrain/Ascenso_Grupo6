using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Persistencia de los listados de ofertas (mostrar-ofertas-compromiso-historial, tarea 2.1) sobre SQLite en memoria,
/// como el resto de las pruebas de persistencia de S4.
/// </summary>
public sealed class ConsultaListadosOfertasEfCoreTests : IAsyncLifetime
{
    private static readonly Guid Maria = Guid.Parse("aaaaaaaa-5555-5555-5555-555555555551");
    private static readonly Guid Pedro = Guid.Parse("aaaaaaaa-5555-5555-5555-555555555552");
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-5555-5555-5555-555555555551");
    private static readonly Guid Salud = Guid.Parse("bbbbbbbb-5555-5555-5555-555555555552");
    private static readonly Guid Universidad = Guid.Parse("dddddddd-5555-5555-5555-555555555551");

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();
        db.ReferenciasProgramas.Add(new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo));
        db.ReferenciasPersonas.Add(new ReferenciaPersona(Maria, "V-12345678", "María Gómez"));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(ahora);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private static Oferta CrearOferta(Guid postulanteId, Guid programaId, Guid postulacionId, DateOnly fechaLimite, EstadoOferta estado) =>
        new(
            Guid.NewGuid(),
            postulacionId,
            postulanteId,
            programaId,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(1200m, "USD"),
            8,
            true,
            new CondicionesPermanencia(15m, 20, "Notas semestrales"),
            new FechaLimite(fechaLimite),
            "ofertas/carta.pdf",
            estado);

    [Fact]
    public async Task Candidatas_PersonaSinProyectarDevuelveNombreNulo_YDosOfertasDeLaMismaPostulacionDevuelvenLaPendiente()
    {
        var postulacionMaria = Guid.NewGuid();
        var postulacionPedro = Guid.NewGuid();
        Oferta pendiente;
        await using (var db = CrearContexto())
        {
            db.PostulacionesSeleccionadas.AddRange(
                new ReferenciaPostulacionSeleccionada(postulacionMaria, Maria, Ingenieria, Universidad, Guid.NewGuid(), "2026-2"),
                new ReferenciaPostulacionSeleccionada(postulacionPedro, Pedro, Ingenieria, Universidad, Guid.NewGuid(), "2026-2"),
                new ReferenciaPostulacionSeleccionada(Guid.NewGuid(), Maria, Salud, Universidad, Guid.NewGuid(), "2026-2"));
            pendiente = CrearOferta(Maria, Ingenieria, postulacionMaria, new DateOnly(2026, 10, 15), EstadoOferta.Pendiente);
            db.Ofertas.AddRange(
                CrearOferta(Maria, Ingenieria, postulacionMaria, new DateOnly(2026, 10, 30), EstadoOferta.Rechazada),
                pendiente);
            await db.SaveChangesAsync();
        }

        await using var lectura = CrearContexto();
        var consulta = new ConsultaListadosOfertasEfCore(lectura);
        var handler = new ListarPostulacionesCandidatasHandler(
            consulta, new RelojFijo(new DateTimeOffset(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4))));

        var filas = await handler.Handle(
            new ListarPostulacionesCandidatasQuery(new ActorActual(Guid.NewGuid(), "COORDINADOR", [Ingenieria]), Ingenieria),
            CancellationToken.None);

        Assert.Equal(2, filas.Count);
        var maria = Assert.Single(filas, f => f.PostulanteId == Maria);
        Assert.Equal("María Gómez", maria.NombrePostulante);
        Assert.Equal("V-12345678", maria.Cedula);
        Assert.Equal(pendiente.Id, maria.Oferta!.OfertaId);
        Assert.False(maria.PuedeGenerarOferta);
        var pedro = Assert.Single(filas, f => f.PostulanteId == Pedro);
        Assert.Null(pedro.NombrePostulante);
        Assert.Null(pedro.Cedula);
        Assert.Null(pedro.Oferta);
        Assert.True(pedro.PuedeGenerarOferta);
    }

    [Fact]
    public async Task MisOfertas_SoloLasDelTitularConElNombreDelPrograma()
    {
        await using (var db = CrearContexto())
        {
            db.Ofertas.AddRange(
                CrearOferta(Maria, Ingenieria, Guid.NewGuid(), new DateOnly(2026, 10, 15), EstadoOferta.Pendiente),
                CrearOferta(Maria, Salud, Guid.NewGuid(), new DateOnly(2026, 9, 1), EstadoOferta.Rechazada),
                CrearOferta(Pedro, Ingenieria, Guid.NewGuid(), new DateOnly(2026, 10, 15), EstadoOferta.Pendiente));
            await db.SaveChangesAsync();
        }

        await using var lectura = CrearContexto();
        var ofertas = await new ConsultaListadosOfertasEfCore(lectura).ListarPorPostulanteAsync(Maria);

        Assert.Equal(2, ofertas.Count);
        Assert.All(ofertas, o => Assert.Equal(Maria, o.Oferta.PostulanteId));
        Assert.Equal("Becas Ingeniería", Assert.Single(ofertas, o => o.Oferta.ProgramaId == Ingenieria).NombrePrograma);
        Assert.Null(Assert.Single(ofertas, o => o.Oferta.ProgramaId == Salud).NombrePrograma);
    }
}
