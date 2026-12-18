using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S2.CatalogoFondos.UnitTests;

/// <summary>Política de consecuencias del programa (RF-25, HU-25.1; design.md §1 y §2).</summary>
public sealed class PoliticaConsecuenciasDominioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HU25_1_E1_PoliticaConDosConsecuencias_SeCreaConEsasDos()
    {
        var politica = PoliticaConsecuencias.Crear(
            [Consecuencia.SUSPENSION, Consecuencia.LLAMADO_ATENCION],
            "  Primero un llamado de atención; si reincide, suspensión.  ");

        Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], politica.Contempladas);
        Assert.Equal("Primero un llamado de atención; si reincide, suspensión.", politica.Descripcion);
        Assert.True(politica.Contempla(Consecuencia.SUSPENSION));
        Assert.False(politica.Contempla(Consecuencia.REVOCACION));
    }

    [Fact]
    public void HU25_1_E2_NingunaConsecuenciaMarcada_SeRechazaConElMensajeLiteral()
    {
        foreach (var vacia in new IEnumerable<Consecuencia>?[] { null, [] })
        {
            var ex = Assert.Throws<ExcepcionDeDominio>(() => PoliticaConsecuencias.Crear(vacia, "Descripción"));
            Assert.Equal("Marca al menos una consecuencia de la política del programa.", ex.Message);
            Assert.Equal("POLITICA_SIN_CONSECUENCIAS", ex.Codigo);
        }
    }

    [Fact]
    public void Duplicados_SeEliminan_Y_ElOrdenEsElDeGravedad()
    {
        var politica = PoliticaConsecuencias.Crear(
            [Consecuencia.REVOCACION, Consecuencia.LLAMADO_ATENCION, Consecuencia.REVOCACION],
            null);

        Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.REVOCACION], politica.Contempladas);
        Assert.Equal(string.Empty, politica.Descripcion);
        Assert.Equal("LLAMADO_ATENCION||REVOCACION", politica.ContempladasTexto);
    }

    [Fact]
    public void DescripcionMayorA4000Caracteres_SeRechaza()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaConsecuencias.Crear([Consecuencia.SUSPENSION], new string('x', 4001)));

        Assert.Equal("DESCRIPCION_POLITICA_EXCEDIDA", ex.Codigo);
    }

    [Fact]
    public void ConsecuenciaFueraDeLaEnumeracion_SeRechaza()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaConsecuencias.Crear([(Consecuencia)99], null));

        Assert.Equal("CONSECUENCIA_DESCONOCIDA", ex.Codigo);
    }

    [Fact]
    public void HU25_1_E9_ProgramaSinCondiciones_NoRegistraLaPoliticaNiCambiaLaVersion()
    {
        var programa = ProgramaIngenieria();
        var versionAntes = programa.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            programa.ConfigurarPoliticaConsecuencias(PoliticaConsecuencias.Crear([Consecuencia.SUSPENSION], null), Ahora));

        Assert.Equal("Este programa no tiene condiciones de permanencia definidas.", ex.Message);
        Assert.Equal("PROGRAMA_SIN_CONDICIONES", ex.Codigo);
        Assert.Null(programa.PoliticaConsecuencias);
        Assert.Equal(versionAntes, programa.Version);
    }

    [Fact]
    public void HU25_1_E1_PoliticaRegistrada_IncrementaVersionYRegistraElEvento()
    {
        var programa = ProgramaConCondiciones();
        var versionAntes = programa.Version;
        programa.LimpiarEventos();

        programa.ConfigurarPoliticaConsecuencias(
            PoliticaConsecuencias.Crear([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], "Política"),
            Ahora);

        Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], programa.PoliticaConsecuencias!.Contempladas);
        Assert.Equal(versionAntes + 1, programa.Version);
        var evento = Assert.Single(programa.EventosPendientes.OfType<PoliticaConsecuenciasConfiguradaEvento>());
        Assert.Equal(programa.Id, evento.ProgramaId);
        Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], evento.Contempladas);
    }

    [Fact]
    public void HU25_1_LaPoliticaGuardadaReemplazaALaAnterior()
    {
        var programa = ProgramaConCondiciones();
        programa.ConfigurarPoliticaConsecuencias(
            PoliticaConsecuencias.Crear([Consecuencia.LLAMADO_ATENCION, Consecuencia.REVOCACION], "Antes"),
            Ahora);

        programa.ConfigurarPoliticaConsecuencias(
            PoliticaConsecuencias.Crear([Consecuencia.LLAMADO_ATENCION], "Después"),
            Ahora.AddDays(1));

        Assert.Equal([Consecuencia.LLAMADO_ATENCION], programa.PoliticaConsecuencias!.Contempladas);
        Assert.False(programa.PoliticaConsecuencias.Contempla(Consecuencia.REVOCACION));
        Assert.Equal("Después", programa.PoliticaConsecuencias.Descripcion);
    }

    private static Programa ProgramaIngenieria() =>
        Programa.Crear(
            "Becas Ingeniería",
            new CodigoPeriodo("2026-2"),
            cupoBecarios: 20,
            duracionPeriodos: 8,
            montoPorPeriodo: 2000m,
            moneda: "USD",
            modalidadPago: ModalidadPago.SEMESTRAL,
            alcance: AlcancePrograma.COMPLETO,
            permiteAcumulacion: false,
            Ahora);

    private static Programa ProgramaConCondiciones()
    {
        var programa = ProgramaIngenieria();
        programa.ConfigurarCondiciones(CondicionesPermanencia.Crear(14m, false, null, ["Entrega del reporte académico"], 4, ""));
        return programa;
    }
}

/// <summary>Autorización de la política de consecuencias (HU-25.1 E7, FA-4; C17).</summary>
public sealed class PoliticaConsecuenciasAutorizacionTests
{
    private static readonly Guid BecasIngenieria = Guid.NewGuid();
    private static readonly Guid BecasSalud = Guid.NewGuid();

    [Fact]
    public void Direccion_TieneAlcanceGlobal()
    {
        Ascenso.S2.CatalogoFondos.Application.Puertos.PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias(
            new(Guid.NewGuid(), "DIRECCION"), BecasIngenieria);
    }

    [Fact]
    public void CoordinadorAsignado_PuedeGestionarSuPrograma()
    {
        Ascenso.S2.CatalogoFondos.Application.Puertos.PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias(
            new(Guid.NewGuid(), "COORDINADOR", [BecasIngenieria]), BecasIngenieria);
    }

    [Theory]
    [InlineData("COORDINADOR", true)]   // HU-25.1 E7: Carla coordina Becas Salud, no Becas Ingeniería
    [InlineData("COORDINADOR", false)]  // sin lista de programas asignados: fail closed
    [InlineData("FINANZAS", true)]
    public void HU25_1_E7_OtroRolOProgramaAjeno_NoAccede(string rol, bool conProgramas)
    {
        var actor = new Ascenso.S2.CatalogoFondos.Application.Puertos.ActorSolicitudCatalogo(
            Guid.NewGuid(), rol, conProgramas ? [BecasSalud] : null);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Ascenso.S2.CatalogoFondos.Application.Puertos.PoliticaAutorizacionProgramas.ExigirGestionPoliticaConsecuencias(
                actor, BecasIngenieria));

        Assert.Equal("ACCESO_DENEGADO_PROGRAMAS", ex.Codigo);
    }
}
