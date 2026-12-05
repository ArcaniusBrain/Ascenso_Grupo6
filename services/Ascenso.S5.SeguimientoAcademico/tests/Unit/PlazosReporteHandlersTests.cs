using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.PlazosReporte;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Registro y consulta de la fecha límite de reportes (HU-24.1 Escenario 7).</summary>
public sealed class PlazosReporteHandlersTests
{
    private readonly ReferenciasEnMemoria _referencias = new();
    private readonly RepositoriosEnMemoria _repos;
    private readonly UnidadTrabajoEnMemoria _unidad = new();

    public PlazosReporteHandlersTests() => _repos = new RepositoriosEnMemoria(_referencias);

    private RegistrarPlazoReporteHandler Registrar() => new(_repos, _referencias, _unidad);

    [Fact]
    public async Task HU24_1_E7_RegistroDeLaFechaLimitePorElCoordinador()
    {
        var dto = await Registrar().Handle(
            new RegistrarPlazoReporteCommand(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, "2026-2", new DateOnly(2027, 2, 20)),
            CancellationToken.None);

        Assert.Equal(new DateOnly(2027, 2, 20), dto.FechaLimite);
        Assert.Equal("2026-2", dto.CodigoPeriodo);
        Assert.Single(_repos.Plazos);
        Assert.Equal(1, _unidad.Confirmaciones);
        Assert.Empty(_unidad.Decisiones);

        var consultado = await new ConsultarPlazoReporteHandler(_repos).Handle(
            new ConsultarPlazoReporteQuery(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, "2026-2"),
            CancellationToken.None);
        Assert.Equal(dto, consultado);
    }

    [Fact]
    public async Task PeriodoNoRegistrado_NoSeRegistraElPlazo()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Registrar().Handle(
            new RegistrarPlazoReporteCommand(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, "2027-1", new DateOnly(2027, 7, 20)),
            CancellationToken.None));

        Assert.Equal("PERIODO_NO_REGISTRADO", ex.Codigo);
        Assert.Empty(_repos.Plazos);
    }

    [Fact]
    public async Task PlazoDuplicado_SeRechazaConConflicto()
    {
        var comando = new RegistrarPlazoReporteCommand(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, "2026-2", new DateOnly(2027, 2, 20));
        await Registrar().Handle(comando, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ExcepcionPlazoDuplicado>(() => Registrar().Handle(comando, CancellationToken.None));

        Assert.Equal("PLAZO_YA_REGISTRADO", ex.Codigo);
        Assert.Single(_repos.Plazos);
    }

    [Fact]
    public async Task CoordinadorDeOtroPrograma_NoRegistraElPlazo()
    {
        var otro = new ActorActual(Escenario.Coordinador, "COORDINADOR", [Escenario.BecasArte]);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Registrar().Handle(
            new RegistrarPlazoReporteCommand(otro, Escenario.BecasIngenieria, "2026-2", new DateOnly(2027, 2, 20)),
            CancellationToken.None));

        Assert.Equal("PROGRAMA_NO_ASIGNADO", ex.Codigo);
    }

    [Fact]
    public async Task ConsultarPlazoInexistente_NoEncontrado()
    {
        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => new ConsultarPlazoReporteHandler(_repos).Handle(
            new ConsultarPlazoReporteQuery(Escenario.CoordinadorIngenieria(), Escenario.BecasIngenieria, "2026-2"),
            CancellationToken.None));

        Assert.Equal("PLAZO_NO_ENCONTRADO", ex.Codigo);
    }
}
