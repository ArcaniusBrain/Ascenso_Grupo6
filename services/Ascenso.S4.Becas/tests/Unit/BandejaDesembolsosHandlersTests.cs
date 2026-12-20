using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas de aplicación de las bandejas de Finanzas (mostrar-desembolsos-pagos D2; HU-19.1 paso 1, HU-20.1 paso 1 y
/// FA-7): alcance global, alcance por programas asignados y rechazo de cualquier otro rol.
/// </summary>
public sealed class BandejaDesembolsosHandlersTests
{
    private static readonly Guid ProgramaIngenieria = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid ProgramaSalud = Guid.Parse("cccccccc-3333-3333-3333-333333333333");
    private static readonly Guid FinanzasId = Guid.Parse("99999999-ffff-ffff-ffff-999999999999");
    private static readonly Guid CarlaId = Guid.Parse("77777777-cccc-cccc-cccc-777777777777");
    private static readonly DateOnly Desde = new(2026, 12, 1);
    private static readonly DateOnly Hasta = new(2026, 12, 31);

    private sealed class ConsultaBandejaEspia : IConsultaBandejaDesembolsos
    {
        public FiltroBandejaDesembolsos? UltimoFiltroDesembolsos { get; private set; }
        public FiltroCalendariosFinanzas? UltimoFiltroCalendarios { get; private set; }

        public Task<IReadOnlyList<DesembolsoBandejaDto>> ListarDesembolsosAsync(
            FiltroBandejaDesembolsos filtro,
            CancellationToken ct = default)
        {
            UltimoFiltroDesembolsos = filtro;
            return Task.FromResult<IReadOnlyList<DesembolsoBandejaDto>>([]);
        }

        public Task<IReadOnlyList<CalendarioBecaResumenDto>> ListarCalendariosAsync(
            FiltroCalendariosFinanzas filtro,
            CancellationToken ct = default)
        {
            UltimoFiltroCalendarios = filtro;
            return Task.FromResult<IReadOnlyList<CalendarioBecaResumenDto>>([]);
        }
    }

    [Fact]
    public async Task DesembolsosDelMes_FinanzasGlobal_ConsultaSinLimitarProgramas()
    {
        var consulta = new ConsultaBandejaEspia();
        var handler = new ListarDesembolsosFinanzasHandler(consulta);

        await handler.Handle(
            new ListarDesembolsosFinanzasQuery(new ActorActual(FinanzasId, "FINANZAS"), Desde, Hasta, null, "programado"),
            CancellationToken.None);

        var filtro = Assert.IsType<FiltroBandejaDesembolsos>(consulta.UltimoFiltroDesembolsos);
        Assert.Null(filtro.Programas);
        Assert.Equal(Desde, filtro.Desde);
        Assert.Equal(Hasta, filtro.Hasta);
        Assert.Equal(EstadoDesembolso.Programado, filtro.Estado);
        Assert.Null(filtro.ProgramaId);
    }

    [Fact]
    public async Task DesembolsosDelMes_FinanzasConProgramasAsignados_SoloConsultaEsosProgramas()
    {
        var consulta = new ConsultaBandejaEspia();
        var handler = new ListarDesembolsosFinanzasHandler(consulta);
        var actor = new ActorActual(FinanzasId, "FINANZAS", [ProgramaIngenieria]);

        await handler.Handle(
            new ListarDesembolsosFinanzasQuery(actor, Desde, Hasta, ProgramaIngenieria, null),
            CancellationToken.None);

        var filtro = Assert.IsType<FiltroBandejaDesembolsos>(consulta.UltimoFiltroDesembolsos);
        Assert.Equal([ProgramaIngenieria], filtro.Programas);
        Assert.Equal(ProgramaIngenieria, filtro.ProgramaId);
        Assert.Null(filtro.Estado);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ListarDesembolsosFinanzasQuery(actor, Desde, Hasta, ProgramaSalud, null),
                CancellationToken.None));
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", ex.Codigo);
    }

    [Theory]
    [InlineData("COORDINADOR")]
    [InlineData("BECARIO")]
    [InlineData("DIRECCION")]
    public async Task UnaCoordinadoraNoEncuentraLaBandeja_CualquierRolDistintoDeFinanzasRecibe403(string rol)
    {
        var consulta = new ConsultaBandejaEspia();
        var actor = new ActorActual(CarlaId, rol, [ProgramaSalud]);

        var exDesembolsos = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new ListarDesembolsosFinanzasHandler(consulta).Handle(
                new ListarDesembolsosFinanzasQuery(actor, Desde, Hasta, null, null),
                CancellationToken.None));
        var exCalendarios = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new ListarCalendariosFinanzasHandler(consulta).Handle(
                new ListarCalendariosFinanzasQuery(actor, "2026-2", null, false),
                CancellationToken.None));

        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exDesembolsos.Codigo);
        Assert.Equal(MensajesBeca.AccesoDenegadoCalendario, exDesembolsos.Message);
        Assert.Equal("ACCESO_DENEGADO_CALENDARIO", exCalendarios.Codigo);
        Assert.Null(consulta.UltimoFiltroDesembolsos);
        Assert.Null(consulta.UltimoFiltroCalendarios);
    }

    [Fact]
    public async Task SinUsuario_Rechaza401()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new ListarDesembolsosFinanzasHandler(new ConsultaBandejaEspia()).Handle(
                new ListarDesembolsosFinanzasQuery(null, Desde, Hasta, null, null),
                CancellationToken.None));
        Assert.Equal("NO_AUTENTICADO", ex.Codigo);
    }

    [Theory]
    [InlineData(null, "2026-12-31", null)]
    [InlineData("2026-12-01", null, null)]
    [InlineData("2026-12-31", "2026-12-01", null)]
    [InlineData("2026-12-01", "2026-12-31", "Inventado")]
    [InlineData("2026-12-01", "2026-12-31", "9")]
    public async Task FiltrosInvalidos_Rechazan400SinConsultar(string? desde, string? hasta, string? estado)
    {
        var consulta = new ConsultaBandejaEspia();

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            new ListarDesembolsosFinanzasHandler(consulta).Handle(
                new ListarDesembolsosFinanzasQuery(
                    new ActorActual(FinanzasId, "FINANZAS"),
                    desde is null ? null : DateOnly.Parse(desde),
                    hasta is null ? null : DateOnly.Parse(hasta),
                    null,
                    estado),
                CancellationToken.None));

        Assert.Equal(FiltrosBandejaFinanzas.CodigoFiltroInvalido, ex.Codigo);
        Assert.Null(consulta.UltimoFiltroDesembolsos);
    }

    [Fact]
    public async Task BecaSinCalendario_ListaCalendariosDelPeriodoConFiltroNormalizado()
    {
        var consulta = new ConsultaBandejaEspia();
        var handler = new ListarCalendariosFinanzasHandler(consulta);

        await handler.Handle(
            new ListarCalendariosFinanzasQuery(new ActorActual(FinanzasId, "FINANZAS"), " 2026-2 ", Guid.Empty, true),
            CancellationToken.None);

        var filtro = Assert.IsType<FiltroCalendariosFinanzas>(consulta.UltimoFiltroCalendarios);
        Assert.Equal("2026-2", filtro.CodigoPeriodo);
        Assert.Null(filtro.Programas);
        Assert.Null(filtro.ProgramaId);
        Assert.True(filtro.SoloIncompletos);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            handler.Handle(
                new ListarCalendariosFinanzasQuery(new ActorActual(FinanzasId, "FINANZAS"), "  ", null, false),
                CancellationToken.None));
        Assert.Equal(FiltrosBandejaFinanzas.CodigoFiltroInvalido, ex.Codigo);
    }
}
