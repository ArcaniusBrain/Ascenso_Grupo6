using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Monto de la renovación y reserva solo del exceso sobre la duración original (RF-26, R31 + R32, decisiones del
/// usuario del 17-dic-2026).
/// </summary>
public sealed class CompromisoRenovacionTests
{
    private static Beca BecaConTramos(params (string Periodo, decimal Monto)[] tramos) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            FabricaBecasPrueba.ProgramaIngenieria,
            Guid.NewGuid(),
            EstadoBeca.Activa,
            Alcance.Completo,
            ModalidadPago.Mensual,
            tramos.Select(t => new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(t.Periodo), new Dinero(t.Monto, "USD"), OrigenTramo.Oferta)));

    [Fact]
    public void MontoFijadoConElUltimoPeriodoDeLaBeca()
    {
        var beca = BecaConTramos(("2026-2", 2000m), ("2026-1", 1500m));

        Assert.Equal(new Dinero(2000m, "USD"), beca.MontoRenovacion());
    }

    [Fact]
    public void BecaSinTramos_NoTieneMontoDeRenovacion()
    {
        var beca = BecaConTramos();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.MontoRenovacion());

        Assert.Equal("BECA_SIN_TRAMO", ex.Codigo);
    }

    [Fact]
    public void RenovacionDentroDeLaDuracionOriginal_NoExcede()
    {
        var beca = BecaConTramos(("2026-1", 1200m), ("2026-2", 1200m));

        var compromiso = beca.CalcularCompromisoRenovacion(duracionOriginalPeriodos: 4);

        Assert.False(compromiso.ExcedeDuracionOriginal);
        Assert.Equal(1200m, compromiso.Monto.Cantidad);
    }

    [Fact]
    public void RenovacionQueExcedeLaDuracionOriginal_Excede()
    {
        var beca = BecaConTramos(("2026-1", 1200m), ("2026-2", 1200m));

        var compromiso = beca.CalcularCompromisoRenovacion(duracionOriginalPeriodos: 2);

        Assert.True(compromiso.ExcedeDuracionOriginal);
    }

    [Fact]
    public void DuracionOriginalNoPositiva_SeRechaza()
    {
        var beca = BecaConTramos(("2026-2", 1200m));

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.CalcularCompromisoRenovacion(0));

        Assert.Equal("DURACION_ORIGINAL_INVALIDA", ex.Codigo);
    }

    [Fact]
    public void SolicitudQueExcede_ExigeReserva_YLaCubierta_NoLaAdmite()
    {
        var ventana = VentanaRenovacionTests.Ventana();
        var ahora = FabricaBecasPrueba.EnCaracas(2026, 12, 5, 10);
        var excede = new CompromisoRenovacion(new Dinero(1200m, "USD"), ExcedeDuracionOriginal: true);
        var cubierta = excede with { ExcedeDuracionOriginal = false };

        var sinReserva = Assert.Throws<ExcepcionDeDominio>(() =>
            FabricaBecasPrueba.Crear().SolicitarRenovacion(Guid.NewGuid(), ventana, excede, null, Guid.NewGuid(), Guid.NewGuid(), ahora));
        var conReserva = Assert.Throws<ExcepcionDeDominio>(() =>
            FabricaBecasPrueba.Crear().SolicitarRenovacion(Guid.NewGuid(), ventana, cubierta, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ahora));

        Assert.Equal("RESERVA_RENOVACION_INCOHERENTE", sinReserva.Codigo);
        Assert.Equal("RESERVA_RENOVACION_INCOHERENTE", conReserva.Codigo);

        var reservaId = Guid.NewGuid();
        var solicitud = FabricaBecasPrueba.Crear()
            .SolicitarRenovacion(Guid.NewGuid(), ventana, excede, reservaId, Guid.NewGuid(), Guid.NewGuid(), ahora);
        Assert.Equal(reservaId, solicitud.ReservaId);
        Assert.True(solicitud.ExcedeDuracionOriginal);
    }
}
