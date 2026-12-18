using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>Consultas y persistencia del cierre de ventanas de renovación con EF Core sobre SQLite (RF-26, HU-26.2).</summary>
public sealed class PersistenciaCierreRenovacionTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly CodigoPeriodo Periodo = new("2027-1");
    private static readonly DateTimeOffset TrasCierre = new(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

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

    private static Beca NuevaBeca(EstadoBeca estado = EstadoBeca.Activa, string periodoTramo = "2026-2") =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), Ingenieria, Guid.NewGuid(), estado, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(periodoTramo), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);

    [Fact]
    public async Task PaginaLasCandidatasSinRepetir()
    {
        await using (var db = CrearContexto())
        {
            db.Becas.AddRange(Enumerable.Range(0, 250).Select(_ => NuevaBeca()));
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var consulta = new ConsultaCierreRenovacionEfCore(db);
            var vistas = new List<Guid>();
            Guid? despuesDe = null;
            var paginas = 0;

            while (true)
            {
                var pagina = await consulta.ListarIdsCandidatasInactivacionAsync(Ingenieria, "2027-1", despuesDe, 100);
                paginas++;
                vistas.AddRange(pagina);
                if (pagina.Count < 100)
                {
                    break;
                }

                despuesDe = pagina[^1];
            }

            Assert.Equal(3, paginas);
            Assert.Equal(250, vistas.Count);
            Assert.Equal(250, vistas.Distinct().Count());
        }
    }

    [Fact]
    public async Task LasCandidatasExcluyenPendientesAprobadasExcepcionesYBecasDelPeriodo()
    {
        var ventana = VentanaRenovacion.Definir(
            Guid.NewGuid(), Ingenieria, Periodo, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), Guid.NewGuid(), TrasCierre.AddDays(-20));
        var sinSolicitud = NuevaBeca();
        var pendiente = NuevaBeca();
        var rechazada = NuevaBeca();
        var exceptuada = NuevaBeca();
        var delPeriodo = NuevaBeca(periodoTramo: "2027-1");
        var suspendida = NuevaBeca(EstadoBeca.Suspendida);
        var solicitudAt = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-4));

        pendiente.SolicitarRenovacion(Guid.NewGuid(), ventana, pendiente.CalcularCompromisoRenovacion(4), null, Guid.NewGuid(), Guid.NewGuid(), solicitudAt);
        var sol = rechazada.SolicitarRenovacion(Guid.NewGuid(), ventana, rechazada.CalcularCompromisoRenovacion(4), null, Guid.NewGuid(), Guid.NewGuid(), solicitudAt);
        rechazada.RechazarRenovacion(sol.Id, "No se renueva", Guid.NewGuid(), Guid.NewGuid(), solicitudAt.AddDays(1));
        exceptuada.RegistrarExcepcionRenovacion(Periodo, "Excepción del programa", Guid.NewGuid(), solicitudAt);

        await using (var db = CrearContexto())
        {
            db.VentanasRenovacion.Add(ventana);
            db.Becas.AddRange(sinSolicitud, pendiente, rechazada, exceptuada, delPeriodo, suspendida);
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var consulta = new ConsultaCierreRenovacionEfCore(db);

            var candidatas = await consulta.ListarIdsCandidatasInactivacionAsync(Ingenieria, "2027-1", null, 100);
            Assert.Equal(new[] { sinSolicitud.Id, rechazada.Id }.Order(), candidatas.Order());
            Assert.True(await consulta.ExisteSolicitudPendienteAsync(Ingenieria, "2027-1"));
            Assert.Equal([ventana.Id], await consulta.ListarVentanasPorCompletarAsync(TrasCierre));
            Assert.Empty(await consulta.ListarVentanasPorCompletarAsync(new DateTimeOffset(2026, 12, 15, 23, 59, 0, TimeSpan.FromHours(-4))));

            var excepcion = Assert.Single((await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(exceptuada.Id))!.ExcepcionesRenovacion);
            Assert.Equal("Excepción del programa", excepcion.Justificacion.Texto);
        }
    }

    [Fact]
    public async Task BecasSinSolicitud_IncluyeInactivadasPorEsteCierreYNoOtrasInactivas()
    {
        var activa = NuevaBeca();
        var inactivadaPorCierre = NuevaBeca(EstadoBeca.Inactiva);
        var inactivaPorPausa = NuevaBeca(EstadoBeca.Inactiva);

        await using (var db = CrearContexto())
        {
            db.Becas.AddRange(activa, inactivadaPorCierre, inactivaPorPausa);
            db.RegistrosDecision.Add(RegistroDecision.CrearAutomatica(
                TipoDecision.INACTIVACION,
                SujetoRef.DesdeGuid(TipoSujeto.BECA, inactivadaPorCierre.Id),
                TrasCierre,
                "No solicitó la renovación dentro de la ventana",
                "S4",
                Guid.NewGuid(),
                programaId: Ingenieria,
                datosJson: "{\"codigoPeriodo\":\"2027-1\",\"motivo\":\"SIN_SOLICITUD\"}"));
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var items = await new ConsultaCierreRenovacionEfCore(db).ListarBecasSinSolicitudAsync(Ingenieria, "2027-1");

            Assert.Equal(
                new[] { activa.Id, inactivadaPorCierre.Id }.Order(),
                items.Select(i => i.BecaId).Order());
        }
    }
}
