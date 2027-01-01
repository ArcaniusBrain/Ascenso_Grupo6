using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public class IndicadoresTests
{
    [Theory]
    [InlineData(EstadoOfertaFinanciera.PENDIENTE, 26000)]
    [InlineData(EstadoOfertaFinanciera.RECHAZADA, 28000)]
    [InlineData(EstadoOfertaFinanciera.EXPIRADA, 28000)]
    public void ReservasSinDuplicarPago(EstadoOfertaFinanciera estado, int esperado)
    {
        var p = Guid.NewGuid();
        var valor = PoliticaPanel.Resumir(new(p, [new(Guid.NewGuid(), p, "2026", 50000, "USD")],
            [new(Guid.NewGuid(), p, 2000, null, "USD", estado)], [],
            [new(Guid.NewGuid(), Guid.NewGuid(), p, "2026", true, 10000, "USD", EstadoRenovacionFinanciera.PENDIENTE)],
            [new(Guid.NewGuid(), Guid.NewGuid(), p, 12000, "USD", true, null)]));
        Assert.Equal(esperado, valor.Disponible);
        Assert.Equal(12000, valor.Ejecutado);
    }

    [Theory]
    [InlineData(EstadoBecaFinanciera.Inactiva, 38000)]
    [InlineData(EstadoBecaFinanciera.Revocada, 40000)]
    public void SoloRevocacionLibera(EstadoBecaFinanciera estado, int esperado)
    {
        var p = Guid.NewGuid();
        var valor = PoliticaPanel.Resumir(new(p, [new(Guid.NewGuid(), p, "2026", 50000, "USD")],
            [new(Guid.NewGuid(), p, 12000, 12000, "USD", EstadoOfertaFinanciera.ACEPTADA)],
            [new(Guid.NewGuid(), p, "USD", [new(Guid.NewGuid(), estado, DateTimeOffset.UtcNow)], estado == EstadoBecaFinanciera.Revocada ? 2000 : null)], [], []));
        Assert.Equal(esperado, valor.Disponible);
        Assert.Equal(0, valor.Ejecutado);
    }

    [Fact]
    public void SinDatosNoEsCeroNiTasaCalculable()
    {
        var panel = PoliticaPanel.Crear(null, DateTime.UtcNow, [], []);
        Assert.Equal("SIN_CICLOS", panel.Indicadores.PostulantesActivos.Estado);
        Assert.Null(panel.Indicadores.TasaAprobacion.Valor);
        Assert.Null(panel.Indicadores.BecariosEnRiesgo.Valor);
        Assert.Null(PoliticaPanel.Resumir(new(Guid.NewGuid(), [], [], [], [], [])).Ejecutado);
    }
}
