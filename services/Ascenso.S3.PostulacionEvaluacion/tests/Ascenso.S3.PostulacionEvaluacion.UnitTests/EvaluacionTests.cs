using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public class EvaluacionTests
{
    [Theory]
    [InlineData("Ensayo", 90, 0, 10)]
    [InlineData("Ensayo", 110, 0, 10)]
    [InlineData("", 100, 0, 10)]
    [InlineData("Ensayo", 100, 10, 0)]
    [InlineData("Ensayo", 100, 5, 5)]
    public void HU07_1_RechazaDatosInvalidos(string nombre, int peso, int min, int max)
    {
        Assert.Throws<ExcepcionDeDominio>(() => new RubricaAplicada(Guid.NewGuid(), Guid.NewGuid(), 1,
            [new(Guid.NewGuid(), nombre, peso, min, max)]));
    }

    [Fact]
    public void HU08_1_CopiaInmutable_Limites_Y_EnvioCompleto()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        CriterioAplicado[] criterios = [new(a, "Ensayo", 40, 0, 10), new(b, "Mérito", 60, 0, 10)];
        var rubrica = new RubricaAplicada(Guid.NewGuid(), Guid.NewGuid(), 1, criterios);
        criterios[0] = criterios[1];
        Assert.Equal(a, rubrica.Criterios[0].Id);
        var e = new Evaluacion(Guid.NewGuid(), Guid.NewGuid(), rubrica);
        void Guardar(params Puntuacion[] notas) => e.Guardar(rubrica, 0, notas, null, true, DateTimeOffset.UtcNow);
        Assert.Equal("Falta puntuar: Mérito.", Assert.Throws<ExcepcionDeDominio>(() =>
            Guardar(new Puntuacion(a, 0, null))).Message);
        Assert.Throws<ExcepcionDeDominio>(() => Guardar(new(a, -1, null), new(b, 10, null)));
        Assert.Throws<ExcepcionDeDominio>(() => Guardar(new(a, 8, null), new(a, 10, null)));
        Assert.Throws<ExcepcionDeDominio>(() => Guardar(new(a, 8, null), new(Guid.NewGuid(), 10, null)));
        Assert.Equal(0, e.Version);
        Guardar(new(a, 0, "Claro"), new(b, 10, null));
        Assert.Equal("Claro", e.Puntuaciones[0].Comentario);
        Assert.NotNull(e.EnviadaUtc);
        Assert.Equal(1, e.Version);
    }
}