using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Reglas de dominio de la ventana de renovación (RF-26, HU-26.1).</summary>
public sealed class VentanaRenovacionTests
{
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");

    internal static VentanaRenovacion Ventana(
        DateOnly? apertura = null,
        DateOnly? cierre = null,
        Guid? programaId = null,
        string periodo = "2027-1") =>
        VentanaRenovacion.Definir(
            Guid.NewGuid(),
            programaId ?? FabricaBecasPrueba.ProgramaIngenieria,
            new CodigoPeriodo(periodo),
            apertura ?? new DateOnly(2026, 12, 1),
            cierre ?? new DateOnly(2026, 12, 15),
            Coordinador,
            FabricaBecasPrueba.Ahora);

    [Fact]
    public void HU26_1_E1_VentanaDefinida_QuedaRegistradaParaElProgramaYElPeriodo()
    {
        var ventana = Ventana();

        Assert.Equal(FabricaBecasPrueba.ProgramaIngenieria, ventana.ProgramaId);
        Assert.Equal("2027-1", ventana.Periodo.Valor);
        Assert.Equal(new DateOnly(2026, 12, 1), ventana.Fechas.Apertura);
        Assert.Equal(new DateOnly(2026, 12, 15), ventana.Fechas.Cierre);
        Assert.Equal(Coordinador, ventana.DefinidaPor);
        Assert.Equal(0, ventana.Version);
    }

    [Fact]
    public void HU26_1_E2_FechasIncoherentes_NoSeGuardaYMuestraElLiteral()
    {
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Ventana(new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 1)));

        Assert.Equal("La fecha de cierre debe ser posterior a la de apertura.", ex.Message);
        Assert.Equal("VENTANA_FECHAS_INCOHERENTES", ex.Codigo);
    }

    [Fact]
    public void VentanaDeUnSoloDia_SeAcepta()
    {
        var ventana = Ventana(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));

        Assert.True(ventana.EstaAbierta(FabricaBecasPrueba.EnCaracas(2026, 12, 1, 23, 59)));
    }

    [Fact]
    public void HU26_1_E7_UltimaHoraDelDiaDeCierre_SigueAbierta()
    {
        var ventana = Ventana();

        Assert.True(ventana.EstaAbierta(FabricaBecasPrueba.EnCaracas(2026, 12, 15, 23, 59)));
        Assert.False(ventana.EstaCerrada(FabricaBecasPrueba.EnCaracas(2026, 12, 15, 23, 59)));
    }

    [Fact]
    public void HU26_1_E8_AntesDeLaApertura_NoEstaAbierta()
    {
        var ventana = Ventana();

        Assert.False(ventana.EstaAbierta(FabricaBecasPrueba.EnCaracas(2026, 11, 28, 10)));
        Assert.False(ventana.EstaCerrada(FabricaBecasPrueba.EnCaracas(2026, 11, 28, 10)));
    }

    [Fact]
    public void HU26_1_E11_PasadaLaMedianocheDelDiaDeCierre_EstaCerrada()
    {
        var ventana = Ventana();

        Assert.False(ventana.EstaAbierta(FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 5)));
        Assert.True(ventana.EstaCerrada(FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 5)));
    }

    [Fact]
    public void VentanaVigente_PrefiereLaAbierta_LuegoLaProxima_LuegoLaUltimaCerrada()
    {
        var cerrada = Ventana(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), periodo: "2026-2");
        var abierta = Ventana(periodo: "2027-1");
        var proxima = Ventana(new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 15), periodo: "2027-2");
        var enVentana = FabricaBecasPrueba.EnCaracas(2026, 12, 5, 10);
        var despues = FabricaBecasPrueba.EnCaracas(2026, 12, 20, 10);
        var alFinal = FabricaBecasPrueba.EnCaracas(2027, 7, 1, 10);

        Assert.Same(abierta, VentanaRenovacion.ElegirVigente([cerrada, abierta, proxima], enVentana));
        Assert.Same(proxima, VentanaRenovacion.ElegirVigente([cerrada, abierta, proxima], despues));
        Assert.Same(proxima, VentanaRenovacion.ElegirVigente([cerrada, abierta, proxima], alFinal));
        Assert.Null(VentanaRenovacion.ElegirVigente([], enVentana));
    }
}
