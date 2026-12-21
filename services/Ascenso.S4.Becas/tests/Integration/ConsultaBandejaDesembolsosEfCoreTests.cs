using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Lecturas de las bandejas de Finanzas sobre el schema de S4 (mostrar-desembolsos-pagos D2): filtro por rango,
/// programa y estado, pago pendiente de confirmar, incidencia, becas sin calendario y solo incompletos.
/// </summary>
public sealed class ConsultaBandejaDesembolsosEfCoreTests : IAsyncLifetime
{
    private static readonly Guid MariaId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid LuciaId = Guid.Parse("33333333-2222-2222-2222-222222222222");
    private static readonly Guid LuisId = Guid.Parse("44444444-2222-2222-2222-222222222222");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid ProgramaSalud = Guid.Parse("77777777-6666-6666-6666-666666666666");
    private static readonly Guid ProgramaArte = Guid.Parse("88888888-6666-6666-6666-666666666666");
    private static readonly Guid UniversidadUcab = Guid.Parse("99999999-8888-8888-8888-888888888888");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(-4));
    private static readonly CodigoPeriodo Periodo = new("2026-2");

    private SqliteConnection _conexion = null!;
    private Guid _becaMaria;
    private Guid _becaLucia;
    private Guid _becaLuis;
    private Guid _desembolsoMariaDic;
    private Guid _desembolsoLuciaDic;
    private Guid _pagoPendienteLucia;
    private Guid _desembolsoMariaNov;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasPersonas.AddRange(
            new ReferenciaPersona(MariaId, "V-20333444", "María Gómez"),
            new ReferenciaPersona(LuciaId, "V-20555666", "Lucía Torres"),
            new ReferenciaPersona(LuisId, "V-20111222", "Luis Pérez"));
        db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(UniversidadUcab, "UCAB"));
        db.ReferenciasProgramas.AddRange(
            new ReferenciaPrograma(ProgramaIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.DirectoUniversidad, montoPorPeriodo: 1200m),
            new ReferenciaPrograma(ProgramaSalud, "Becas Salud", Alcance.Completo, ModalidadPago.Mensual, montoPorPeriodo: 750m),
            new ReferenciaPrograma(ProgramaArte, "Becas Arte", Alcance.Parcial, ModalidadPago.Mensual, montoPorPeriodo: 1800m));

        _desembolsoMariaNov = Guid.NewGuid();
        _desembolsoMariaDic = Guid.NewGuid();
        var mariaNov = new Desembolso(
            _desembolsoMariaNov, Periodo, new DateOnly(2026, 11, 15), new Dinero(500m, "USD"),
            DestinatarioDesembolso.Universidad, EstadoDesembolso.ConIncidencia,
            [
                new Pago(Guid.NewGuid(), new DateOnly(2026, 11, 15), new Dinero(500m, "USD"), "transferencia bancaria",
                    DestinatarioDesembolso.Universidad, Guid.NewGuid(), "Ana Pérez", Ahora.AddDays(-16),
                    EstadoPago.Fallido, Guid.NewGuid(), "Ana Pérez", Ahora.AddDays(-16),
                    TipoIncidenciaPago.Fallido, Guid.NewGuid(), "Ana Pérez", Ahora.AddDays(-15))
            ]);
        var mariaDic = new Desembolso(
            _desembolsoMariaDic, Periodo, new DateOnly(2026, 12, 15), new Dinero(500m, "USD"),
            DestinatarioDesembolso.Universidad, EstadoDesembolso.Programado);
        var mariaCancelado = new Desembolso(
            Guid.NewGuid(), Periodo, new DateOnly(2026, 12, 20), new Dinero(200m, "USD"),
            DestinatarioDesembolso.Universidad, EstadoDesembolso.Cancelado);
        _becaMaria = Guid.NewGuid();
        db.Becas.Add(new Beca(
            _becaMaria, MariaId, ProgramaIngenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo,
            ModalidadPago.DirectoUniversidad,
            [new TramoBeca(Guid.NewGuid(), Periodo, new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            desembolsos: [mariaNov, mariaDic, mariaCancelado]));

        _desembolsoLuciaDic = Guid.NewGuid();
        _pagoPendienteLucia = Guid.NewGuid();
        var luciaDic = new Desembolso(
            _desembolsoLuciaDic, Periodo, new DateOnly(2026, 12, 10), new Dinero(375m, "USD"),
            DestinatarioDesembolso.Becario, EstadoDesembolso.Programado,
            [
                new Pago(_pagoPendienteLucia, new DateOnly(2026, 12, 10), new Dinero(375m, "USD"), "pago móvil",
                    DestinatarioDesembolso.Becario, Guid.NewGuid(), "Ana Pérez", Ahora)
            ]);
        _becaLucia = Guid.NewGuid();
        db.Becas.Add(new Beca(
            _becaLucia, LuciaId, ProgramaSalud, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), Periodo, new Dinero(750m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab,
            desembolsos: [luciaDic]));

        // Luis: beca Activa de Arte sin calendario para 2026-2.
        _becaLuis = Guid.NewGuid();
        db.Becas.Add(new Beca(
            _becaLuis, LuisId, ProgramaArte, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Parcial,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), Periodo, new Dinero(1800m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab));

        // Una beca Otorgada sin calendario: aparece en la lista, pero no entre las incompletas.
        db.Becas.Add(new Beca(
            Guid.NewGuid(), LuisId, ProgramaSalud, Guid.NewGuid(), EstadoBeca.Otorgada, Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), Periodo, new Dinero(750m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab));

        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    [Fact]
    public async Task DesembolsosDelMes_FiltraPorRangoOrdenaPorFechaYTraeNombresYPagoPendiente()
    {
        await using var db = CrearContexto();
        var consulta = new ConsultaBandejaDesembolsosEfCore(db);

        var diciembre = await consulta.ListarDesembolsosAsync(
            new FiltroBandejaDesembolsos(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), null, null, null));

        Assert.Equal(3, diciembre.Count);
        var lucia = diciembre[0];
        Assert.Equal(_desembolsoLuciaDic, lucia.DesembolsoId);
        Assert.Equal(_becaLucia, lucia.BecaId);
        Assert.Equal("Lucía Torres", lucia.BecarioNombre);
        Assert.Equal("Becas Salud", lucia.ProgramaNombre);
        Assert.Equal("Becario", lucia.Destinatario);
        Assert.Equal("Lucía Torres", lucia.DestinatarioNombre);
        Assert.Equal("Programado", lucia.Estado);
        Assert.Equal("Activa", lucia.EstadoBeca);
        Assert.Equal(375m, lucia.Monto);
        Assert.NotNull(lucia.PagoPendiente);
        Assert.Equal(_pagoPendienteLucia, lucia.PagoPendiente!.PagoId);
        Assert.Equal("pago móvil", lucia.PagoPendiente.Metodo);

        var maria = diciembre[1];
        Assert.Equal(_desembolsoMariaDic, maria.DesembolsoId);
        Assert.Equal("María Gómez", maria.BecarioNombre);
        Assert.Equal("Universidad", maria.Destinatario);
        Assert.Equal("UCAB", maria.DestinatarioNombre);
        Assert.Null(maria.PagoPendiente);
        Assert.Equal("Cancelado", diciembre[2].Estado);
    }

    [Fact]
    public async Task DesembolsosDelMes_FiltraPorProgramaPorAlcanceYPorEstado()
    {
        await using var db = CrearContexto();
        var consulta = new ConsultaBandejaDesembolsosEfCore(db);
        var desde = new DateOnly(2026, 11, 1);
        var hasta = new DateOnly(2026, 12, 31);

        var soloIngenieria = await consulta.ListarDesembolsosAsync(
            new FiltroBandejaDesembolsos(desde, hasta, null, ProgramaIngenieria, null));
        Assert.Equal(3, soloIngenieria.Count);
        Assert.All(soloIngenieria, d => Assert.Equal(ProgramaIngenieria, d.ProgramaId));

        var alcanceSalud = await consulta.ListarDesembolsosAsync(
            new FiltroBandejaDesembolsos(desde, hasta, [ProgramaSalud], null, null));
        Assert.Equal(_desembolsoLuciaDic, Assert.Single(alcanceSalud).DesembolsoId);

        var programados = await consulta.ListarDesembolsosAsync(
            new FiltroBandejaDesembolsos(desde, hasta, null, null, EstadoDesembolso.Programado));
        Assert.Equal(2, programados.Count);
        Assert.All(programados, d => Assert.Equal("Programado", d.Estado));

        var conIncidencia = await consulta.ListarDesembolsosAsync(
            new FiltroBandejaDesembolsos(desde, hasta, null, null, EstadoDesembolso.ConIncidencia));
        var fallido = Assert.Single(conIncidencia);
        Assert.Equal(_desembolsoMariaNov, fallido.DesembolsoId);
        Assert.Equal("Fallido", fallido.TipoIncidencia);
        Assert.Null(fallido.PagoPendiente);

        var fueraDeRango = await consulta.ListarDesembolsosAsync(
            new FiltroBandejaDesembolsos(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), null, null, null));
        Assert.Empty(fueraDeRango);
    }

    [Fact]
    public async Task BecaSinCalendario_ApareceConCeroProgramadoYSoloIncompletosExcluyeLasNoActivasYCompletas()
    {
        await using var db = CrearContexto();
        var consulta = new ConsultaBandejaDesembolsosEfCore(db);

        var todas = await consulta.ListarCalendariosAsync(new FiltroCalendariosFinanzas("2026-2", null, null, false));

        Assert.Equal(4, todas.Count);
        var luis = Assert.Single(todas, c => c.BecaId == _becaLuis);
        Assert.Equal("Luis Pérez", luis.BecarioNombre);
        Assert.Equal("Becas Arte", luis.ProgramaNombre);
        Assert.Equal(1800m, luis.MontoAprobado);
        Assert.Equal(0m, luis.TotalProgramado);
        Assert.Equal("USD", luis.Moneda);

        // María: 500 con incidencia + 500 programado; el cancelado de 200 no cuenta.
        var maria = Assert.Single(todas, c => c.BecaId == _becaMaria);
        Assert.Equal(1000m, maria.TotalProgramado);
        Assert.Equal(1200m, maria.MontoAprobado);

        var incompletas = await consulta.ListarCalendariosAsync(new FiltroCalendariosFinanzas("2026-2", null, null, true));
        Assert.Equal(new[] { _becaMaria, _becaLucia, _becaLuis }.OrderBy(x => x), incompletas.Select(c => c.BecaId).OrderBy(x => x));
        Assert.All(incompletas, c => Assert.Equal("Activa", c.EstadoBeca));

        var alcance = await consulta.ListarCalendariosAsync(new FiltroCalendariosFinanzas("2026-2", [ProgramaArte], null, false));
        Assert.Equal(_becaLuis, Assert.Single(alcance).BecaId);

        var otroPeriodo = await consulta.ListarCalendariosAsync(new FiltroCalendariosFinanzas("2027-1", null, null, false));
        Assert.Empty(otroPeriodo);
    }
}
