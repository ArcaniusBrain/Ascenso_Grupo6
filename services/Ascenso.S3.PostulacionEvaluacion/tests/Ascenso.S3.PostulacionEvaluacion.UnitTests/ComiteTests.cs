using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class ComiteTests
{
    [Fact]
    public void HU06_1_E1_E9_ConservaMiembrosAutorYFecha()
    {
        var autor = Guid.NewGuid();
        var fecha = DateTimeOffset.UtcNow;
        var miembros = new MiembroComite[] { new(Guid.NewGuid(), "Ana", false), new(Guid.NewGuid(), "Luis", true) };
        var comite = Comite.Conformar(Guid.NewGuid(), autor, "Carlos", fecha, miembros);
        Assert.Equal(autor, comite.AutorId);
        Assert.Equal(fecha, comite.ModificadoEnUtc);
        Assert.Equal(miembros, comite.Miembros);
    }

    [Theory]
    [InlineData(2, "COMITE_VACIO")]
    [InlineData(4, "SIN_JEFATURA")]
    [InlineData(5, "MIEMBRO_DUPLICADO")]
    [InlineData(8, "VARIAS_JEFATURAS")]
    public void HU06_1_E2_E4_E5_E8_RechazaComposicionInvalida(int escenario, string codigo)
    {
        var ana = new MiembroComite(Guid.NewGuid(), "Ana", escenario != 4);
        MiembroComite[] miembros = escenario == 2 ? [] :
            [ana, escenario == 5 ? ana : new MiembroComite(Guid.NewGuid(), "Luis", escenario == 8)];
        var error = Assert.Throws<ExcepcionDeDominio>(() =>
            Comite.Conformar(Guid.NewGuid(), Guid.NewGuid(), "Carlos", DateTimeOffset.UtcNow, miembros));
        Assert.Equal(codigo, error.Codigo);
    }

    [Fact]
    public void HU06_1_RechazaIdentidadVacia()
    {
        Assert.Throws<ExcepcionDeDominio>(() => new MiembroComite(Guid.Empty, "Ana", true));
    }
}
