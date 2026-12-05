using System.Reflection;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Eventos;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Reglas del agregado ReporteAcademico (HU-24.1, HU-24.2).</summary>
public sealed class ReporteAcademicoTests
{
    private static readonly Guid BecaPedro = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    private static readonly Guid UsuarioPedro = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
    private static readonly Guid EnlaceNorte = Guid.Parse("cccccccc-0000-0000-0000-000000000002");
    private static readonly Guid UniversidadNorte = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

    [Fact]
    public void HU24_1_E1_EntregaCompletaATiempo_QuedaRegistradaSinAlerta()
    {
        var entrega = PlazoReporteTests.Caracas(2027, 2, 15, 10, 0);

        var reporte = Registrar(PlazoReporteTests.Plazo20Feb(), entrega);

        Assert.Equal("2026-2", reporte.Periodo.Valor);
        Assert.Equal(16.5m, reporte.Promedio.Valor);
        Assert.Equal(6, reporte.MateriasAprobadas);
        Assert.Equal(0, reporte.MateriasReprobadas);
        Assert.Equal(EstadoMatricula.INSCRITO, reporte.Matricula.Clasificacion);
        Assert.Equal("Inscrito", reporte.Matricula.TextoOriginal);
        Assert.Equal(entrega, reporte.EntregadoUtc);
        Assert.False(reporte.Tardio);
        Assert.Equal(OrigenReporte.BECARIO, reporte.Origen);
        Assert.Equal(UsuarioPedro, reporte.AutorId);

        var evento = Assert.IsType<ReporteAcademicoRegistrado>(Assert.Single(reporte.EventosPendientes));
        Assert.False(evento.Tardio);
        Assert.Equal(BecaPedro, evento.BecaId);
    }

    [Fact]
    public void HU24_1_E2_FaltaElEstadoDeMatricula_NoSeRegistra()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Registrar(PlazoReporteTests.Plazo20Feb(), PlazoReporteTests.Caracas(2027, 2, 15, 10, 0), estadoMatricula: null));

        Assert.Equal("Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.", ex.Message);
    }

    [Fact]
    public void HU24_2_E6_FaltanLasMateriasReprobadasDesdeLaUniversidad_NoSeRegistra()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            RegistrarEnlace(PlazoReporteTests.Plazo20Feb(), PlazoReporteTests.Caracas(2027, 2, 15, 10, 0), reprobadas: null));

        Assert.Equal(MensajesSeguimiento.DatosIncompletos, ex.Message);
    }

    [Fact]
    public void FaltaElPromedioOLasAprobadas_NoSeRegistra()
    {
        var ahora = PlazoReporteTests.Caracas(2027, 2, 15, 10, 0);
        Assert.Throws<ExcepcionDeDominio>(() => Registrar(null, ahora, promedio: null));
        Assert.Throws<ExcepcionDeDominio>(() => Registrar(null, ahora, aprobadas: null));
        Assert.Throws<ExcepcionDeDominio>(() => Registrar(null, ahora, estadoMatricula: "   "));
    }

    [Fact]
    public void MateriasNegativas_NoSeRegistra()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Registrar(null, PlazoReporteTests.Caracas(2027, 2, 15, 10, 0), reprobadas: -1));

        Assert.Equal("MATERIAS_NEGATIVAS", ex.Codigo);
    }

    [Fact]
    public void HU24_1_E3_EntregaTardia_SeRegistraYQuedaMarcadaTardia()
    {
        var reporte = Registrar(PlazoReporteTests.Plazo20Feb(), PlazoReporteTests.Caracas(2027, 2, 25, 9, 0));

        Assert.True(reporte.Tardio);
        Assert.True(reporte.EsTardio());
        Assert.True(Assert.IsType<ReporteAcademicoRegistrado>(Assert.Single(reporte.EventosPendientes)).Tardio);
    }

    [Fact]
    public void HU24_1_E5_EntregaALas2359DelDiaLimite_NoEsTardia()
    {
        Assert.False(Registrar(PlazoReporteTests.Plazo20Feb(), PlazoReporteTests.Caracas(2027, 2, 20, 23, 59)).Tardio);
    }

    [Fact]
    public void HU24_1_E8_EntregaPasadaLaMedianoche_EsTardia()
    {
        Assert.True(Registrar(PlazoReporteTests.Plazo20Feb(), PlazoReporteTests.Caracas(2027, 2, 21, 0, 5)).Tardio);
    }

    [Fact]
    public void HU24_2_E4_RegistroTardioDesdeLaUniversidad_EsTardioYConservaOrigenYAutor()
    {
        var reporte = RegistrarEnlace(PlazoReporteTests.Plazo20Feb(), PlazoReporteTests.Caracas(2027, 2, 22, 10, 0));

        Assert.True(reporte.Tardio);
        Assert.Equal(OrigenReporte.ENLACE_UNIVERSIDAD, reporte.Origen);
        Assert.Equal(UniversidadNorte, reporte.UniversidadOrigenId);
        Assert.Equal(EnlaceNorte, reporte.AutorId);
    }

    [Fact]
    public void EnlaceSinUniversidadDeOrigen_Falla()
    {
        Assert.Throws<ExcepcionDeDominio>(() =>
            ReporteAcademico.Registrar(
                Guid.NewGuid(), BecaPedro, new CodigoPeriodo("2026-2"), 15m, 5, 0, "Inscrito",
                OrigenReporte.ENLACE_UNIVERSIDAD, null, EnlaceNorte, null,
                PlazoReporteTests.Caracas(2027, 2, 15, 10, 0), new ClasificadorEstadoMatricula()));
    }

    [Fact]
    public void Design8_EntregaSinPlazoRegistrado_SeRegistraSinMarcaDeTardio()
    {
        var reporte = Registrar(plazo: null, PlazoReporteTests.Caracas(2027, 6, 1, 10, 0));

        Assert.False(reporte.Tardio);
    }

    [Fact]
    public void PlazoDeOtroPeriodo_NoSeAcepta()
    {
        Assert.Throws<ExcepcionDeDominio>(() =>
            Registrar(PlazoReporteTests.Plazo20Feb("2027-1"), PlazoReporteTests.Caracas(2027, 2, 15, 10, 0)));
    }

    [Fact]
    public void HU24_2_E5_ElReporteNoExponeNingunaFormaDeModificarse()
    {
        var tipo = typeof(ReporteAcademico);

        var settersPublicos = tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is { IsPublic: true })
            .Select(p => p.Name)
            .ToArray();
        Assert.Empty(settersPublicos);

        // Solo se permiten consultas: ningún método público de instancia devuelve void ni cambia estado.
        var metodosDeInstancia = tipo.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName)
            .Select(m => m.Name)
            .ToArray();
        Assert.Equal(["EsTardio"], metodosDeInstancia);
    }

    private static ReporteAcademico Registrar(
        PlazoReporte? plazo,
        DateTimeOffset ahora,
        decimal? promedio = 16.5m,
        int? aprobadas = 6,
        int? reprobadas = 0,
        string? estadoMatricula = "Inscrito") =>
        ReporteAcademico.Registrar(
            Guid.NewGuid(), BecaPedro, new CodigoPeriodo("2026-2"), promedio, aprobadas, reprobadas, estadoMatricula,
            OrigenReporte.BECARIO, null, UsuarioPedro, plazo, ahora, new ClasificadorEstadoMatricula());

    private static ReporteAcademico RegistrarEnlace(PlazoReporte? plazo, DateTimeOffset ahora, int? reprobadas = 1) =>
        ReporteAcademico.Registrar(
            Guid.NewGuid(), BecaPedro, new CodigoPeriodo("2026-2"), 14m, 5, reprobadas, "Regular",
            OrigenReporte.ENLACE_UNIVERSIDAD, UniversidadNorte, EnlaceNorte, plazo, ahora, new ClasificadorEstadoMatricula());
}
