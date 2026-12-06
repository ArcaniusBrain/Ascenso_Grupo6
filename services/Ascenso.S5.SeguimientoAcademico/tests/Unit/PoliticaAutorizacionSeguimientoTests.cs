using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Autorización de S5 por rol (design.md §6).</summary>
public sealed class PoliticaAutorizacionSeguimientoTests
{
    [Fact]
    public void Becario_DuenoDeLaBeca_RegistraComoBecario()
    {
        Assert.Equal(OrigenReporte.BECARIO,
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(Escenario.Pedro(), Escenario.BecaPedro));
    }

    [Fact]
    public void HU24_1_E4_BecarioSobreBecaAjena_LaVeComoInexistente()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(Escenario.Pedro(), Escenario.BecaLucia));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public void Enlace_DeLaUniversidadDeLaBeca_RegistraComoEnlace()
    {
        Assert.Equal(OrigenReporte.ENLACE_UNIVERSIDAD,
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(Escenario.EnlaceNorte(), Escenario.BecaLucia));
    }

    [Fact]
    public void HU24_2_E3_EnlaceDeOtraUniversidad_LaVeComoInexistente()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(Escenario.EnlaceNorte(), Escenario.BecaPedro));

        Assert.Equal("BECA_NO_ENCONTRADA", ex.Codigo);
    }

    [Fact]
    public void EnlaceSinUniversidad_QuedaBloqueado_FailClosed()
    {
        var enlaceSinUniversidad = new ActorActual(Escenario.EnlaceNorteA, "ENLACE_UNIVERSIDAD");

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(enlaceSinUniversidad, Escenario.BecaLucia));
        Assert.Equal("ENLACE_SIN_UNIVERSIDAD", ex.Codigo);

        var ex2 = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionSeguimiento.ExigirUniversidadDelEnlace(enlaceSinUniversidad));
        Assert.Equal("ENLACE_SIN_UNIVERSIDAD", ex2.Codigo);
    }

    [Fact]
    public void Coordinador_NoRegistraReportes_PeroLeeLosDeSuPrograma()
    {
        Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(Escenario.CoordinadorIngenieria(), Escenario.BecaPedro));

        PoliticaAutorizacionSeguimiento.ExigirLecturaDeBeca(Escenario.CoordinadorIngenieria(), Escenario.BecaPedro);
    }

    [Fact]
    public void CoordinadorDeOtroPrograma_NoLeeNiGestionaPlazos()
    {
        var otro = new ActorActual(Escenario.Coordinador, "COORDINADOR", [Escenario.BecasArte]);

        Assert.Throws<ExcepcionDeDominio>(() => PoliticaAutorizacionSeguimiento.ExigirLecturaDeBeca(otro, Escenario.BecaPedro));
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma(otro, Escenario.BecasIngenieria));
        Assert.Equal("PROGRAMA_NO_ASIGNADO", ex.Codigo);
    }

    [Fact]
    public void RolesSeComparanSinDistinguirMayusculas()
    {
        var enlace = new ActorActual(Escenario.EnlaceNorteA, "enlace_universidad", UniversidadId: Escenario.UniversidadNorte);

        Assert.Equal(OrigenReporte.ENLACE_UNIVERSIDAD,
            PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(enlace, Escenario.BecaLucia));
    }

    [Fact]
    public void SinActor_NoAutenticado()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() => PoliticaAutorizacionSeguimiento.ValidarAutenticado(null));
        Assert.Equal("NO_AUTENTICADO", ex.Codigo);
    }
}
