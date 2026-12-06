using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Clasificación del estado de matrícula en texto libre (ADR-29, C10, R37/A7).</summary>
public sealed class ClasificadorEstadoMatriculaTests
{
    private readonly ClasificadorEstadoMatricula _clasificador = new();

    [Theory]
    [InlineData("Inscrito", EstadoMatricula.INSCRITO)]
    [InlineData("  MATRICULADO ", EstadoMatricula.INSCRITO)]
    [InlineData("Activo", EstadoMatricula.INSCRITO)]
    [InlineData("baja", EstadoMatricula.RETIRADO)]
    [InlineData("Desincorporado", EstadoMatricula.RETIRADO)]
    [InlineData("licencia", EstadoMatricula.CONGELADO)]
    [InlineData("Congelado", EstadoMatricula.CONGELADO)]
    [InlineData("graduado", EstadoMatricula.EGRESADO)]
    [InlineData("Egresádo", EstadoMatricula.EGRESADO)]
    [InlineData("en trámite", EstadoMatricula.NO_RECONOCIDO)]
    public void Clasificar_AplicaElDiccionarioDelAdr29YConservaElTextoOriginal(string texto, EstadoMatricula esperado)
    {
        var resultado = _clasificador.Clasificar(texto);

        Assert.Equal(esperado, resultado.Clasificacion);
        Assert.Equal(texto, resultado.TextoOriginal);
    }

    [Fact]
    public void Normalizar_IgnoraMayusculasAcentosYEspacios()
    {
        Assert.Equal("inscrito", ClasificadorEstadoMatricula.Normalizar("  INSCRÍTO  "));
        Assert.Equal("dealta", ClasificadorEstadoMatricula.Normalizar("De Alta"));
    }
}
