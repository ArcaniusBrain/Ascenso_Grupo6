using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Etiquetas de las condiciones de permanencia que se evalúan (RF-25, HU-25.1; design.md §2).</summary>
public sealed class CondicionesPermanenciaProgramaTests
{
    [Fact]
    public void HU25_1_PromedioEntero_SeMuestraComoEnLaHu()
    {
        var condiciones = CondicionesPermanenciaPrograma.Crear(14m, false, null, []);

        Assert.Equal(["Promedio mínimo 14"], condiciones.Enumerar());
    }

    [Fact]
    public void HU25_1_PromedioConDecimales_UsaComaYSinCerosSobrantes()
    {
        Assert.Equal("Promedio mínimo 14,5", CondicionesPermanenciaPrograma.Crear(14.5m, false, null, []).Enumerar()[0]);
        Assert.Equal("Promedio mínimo 14,25", CondicionesPermanenciaPrograma.Crear(14.25m, false, null, []).Enumerar()[0]);
    }

    [Fact]
    public void HU25_1_SinHorasDeServicio_NoSeEnumeranHoras()
    {
        var condiciones = CondicionesPermanenciaPrograma.Crear(14m, false, 40, ["Entrega del reporte académico"]);

        Assert.Equal(["Promedio mínimo 14", "Entrega del reporte académico"], condiciones.Enumerar());
        Assert.Null(condiciones.HorasServicio);
    }

    [Fact]
    public void HU25_1_ConHorasYDosReportesExigidos_EnumeraEnOrden()
    {
        var condiciones = CondicionesPermanenciaPrograma.Crear(
            15m,
            true,
            40,
            ["Entrega del reporte académico", "  Constancia de inscripción  ", "entrega del reporte académico", ""]);

        Assert.Equal(
            ["Promedio mínimo 15", "Horas de servicio 40", "Entrega del reporte académico", "Constancia de inscripción"],
            condiciones.Enumerar());
    }

    [Fact]
    public void Crear_ConValoresNegativos_LanzaExcepcionDeDominio()
    {
        Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanenciaPrograma.Crear(-1m, false, null, []));
        Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanenciaPrograma.Crear(14m, true, -5, []));
        Assert.Throws<ExcepcionDeDominio>(() => CondicionesPermanenciaPrograma.Crear(14m, true, null, []));
    }
}
