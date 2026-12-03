using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Reglas de dominio del aviso de fecha de revisión de una suspensión (HU-21.3).</summary>
public sealed class AvisoRevisionSuspensionTests
{
    private static readonly DateTimeOffset DiaRevision = FabricaBecasPrueba.EnCaracas(2026, 11, 15, 0, 0);

    [Fact]
    public void HU21_3_E1_LlegaLaFechaDeRevision_RequiereAvisoYLoMarcaUnaSolaVez()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var version = beca.Version;

        Assert.True(beca.RequiereAvisoRevision(DiaRevision));
        var suspension = beca.MarcarAvisoRevisionEnviado(DiaRevision);

        Assert.Equal(DiaRevision, suspension.AvisoRevisionEnviadoUtc);
        Assert.Equal(version + 1, beca.Version);
        var evento = Assert.IsType<RevisionSuspensionAlcanzada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(new DateOnly(2026, 11, 15), evento.FechaRevision);
    }

    [Fact]
    public void HU21_3_E2_ElAvisoNoCambiaElEstadoDeLaBeca()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        beca.MarcarAvisoRevisionEnviado(DiaRevision);

        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.True(beca.DesembolsosEnPausa);
        Assert.NotNull(beca.SuspensionVigente);
    }

    [Fact]
    public void HU21_3_E3_SuspensionIndefinida_NoRequiereAviso()
    {
        var beca = FabricaBecasPrueba.Crear();
        beca.Suspender("Documentación incompleta", "Completar la documentación", null, indefinida: true, FabricaBecasPrueba.Ahora);

        Assert.False(beca.RequiereAvisoRevision(FabricaBecasPrueba.EnCaracas(2027, 6, 1, 12)));
        Assert.Throws<ExcepcionDeDominio>(() => beca.MarcarAvisoRevisionEnviado(FabricaBecasPrueba.EnCaracas(2027, 6, 1, 12)));
    }

    [Fact]
    public void HU21_3_E4_BecaReanudadaAntesDeLaFecha_NoRequiereAviso()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        beca.Reanudar("Constancia entregada el 10/11/2026", FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10));

        Assert.False(beca.RequiereAvisoRevision(DiaRevision));
    }

    [Fact]
    public void HU21_3_E5_ElDiaDeRevisionSeCuentaEnUtcMenos4()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        // 23:00 del 14/11/2026 en UTC-4 equivale a 03:00 del 15/11/2026 en UTC: todavía no es el día de revisión.
        Assert.False(beca.RequiereAvisoRevision(FabricaBecasPrueba.EnCaracas(2026, 11, 14, 23)));
        Assert.False(beca.RequiereAvisoRevision(new DateTimeOffset(2026, 11, 15, 3, 59, 0, TimeSpan.Zero)));

        // 00:00 del 15/11/2026 en UTC-4 ya está dentro del día.
        Assert.True(beca.RequiereAvisoRevision(DiaRevision));
        Assert.True(beca.RequiereAvisoRevision(FabricaBecasPrueba.EnCaracas(2026, 11, 15, 23, 59)));
    }

    [Fact]
    public void HU21_3_AvisoYaEnviado_NoSeDuplica()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        beca.MarcarAvisoRevisionEnviado(DiaRevision);

        Assert.False(beca.RequiereAvisoRevision(DiaRevision.AddHours(1)));
        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.MarcarAvisoRevisionEnviado(DiaRevision.AddHours(1)));
        Assert.Equal("AVISO_REVISION_NO_APLICA", ex.Codigo);
    }

    [Fact]
    public void HU21_3_Pausa_NoGeneraAvisoDeRevisionDeSuspension()
    {
        var beca = FabricaBecasPrueba.EnPausa();

        Assert.False(beca.RequiereAvisoRevision(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 12)));
    }
}
