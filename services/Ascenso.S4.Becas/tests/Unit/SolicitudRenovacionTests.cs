using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Reglas de dominio de la solicitud de renovación (RF-26, HU-26.1).</summary>
public sealed class SolicitudRenovacionTests
{
    private static readonly Guid Pedro = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset El05Dic = FabricaBecasPrueba.EnCaracas(2026, 12, 5, 10);

    private static readonly CompromisoRenovacion Cubierta = new(new Dinero(1200m, "USD"), ExcedeDuracionOriginal: false);

    private static SolicitudRenovacion Solicitar(Beca beca, VentanaRenovacion ventana, DateTimeOffset ahora) =>
        beca.SolicitarRenovacion(Guid.NewGuid(), ventana, Cubierta, null, Guid.NewGuid(), Pedro, ahora);

    [Fact]
    public void HU26_1_E4_SolicitudDentroDeLaVentana_QuedaPendienteConSuFecha()
    {
        var beca = FabricaBecasPrueba.Crear();
        var ventana = VentanaRenovacionTests.Ventana();
        var version = beca.Version;

        var solicitud = Solicitar(beca, ventana, El05Dic);

        Assert.Equal(EstadoSolicitudRenovacion.Pendiente, solicitud.Estado);
        Assert.Equal("2027-1", solicitud.Periodo.Valor);
        Assert.Equal(ventana.Id, solicitud.VentanaRenovacionId);
        Assert.Equal(El05Dic, solicitud.SolicitadaUtc);
        Assert.Equal(Pedro, solicitud.SolicitadaPor);
        Assert.Equal(version + 1, beca.Version);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        var evento = Assert.IsType<RenovacionSolicitada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(solicitud.Id, evento.SolicitudRenovacionId);
        Assert.Equal(1200m, evento.Monto);
    }

    [Fact]
    public void HU26_1_E7_SolicitudALas2359DelDiaDeCierre_QuedaPendiente()
    {
        var beca = FabricaBecasPrueba.Crear();

        var solicitud = Solicitar(beca, VentanaRenovacionTests.Ventana(), FabricaBecasPrueba.EnCaracas(2026, 12, 15, 23, 59));

        Assert.Equal(EstadoSolicitudRenovacion.Pendiente, solicitud.Estado);
    }

    [Theory]
    [InlineData(2026, 12, 18, 10, 0)] // HU-26.1 E5: fuera de la ventana.
    [InlineData(2026, 11, 28, 10, 0)] // HU-26.1 E8: antes de la apertura.
    [InlineData(2026, 12, 16, 0, 5)]  // HU-26.1 E11: pasada la medianoche del día de cierre.
    public void HU26_1_E5_E8_E11_FueraDeLaVentana_NoSeRegistra(int anio, int mes, int dia, int hora, int minuto)
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            Solicitar(beca, VentanaRenovacionTests.Ventana(), FabricaBecasPrueba.EnCaracas(anio, mes, dia, hora, minuto)));

        Assert.Equal("La ventana de renovación para 2027-1 no está abierta.", ex.Message);
        Assert.Empty(beca.SolicitudesRenovacion);
    }

    [Theory]
    [InlineData(EstadoBeca.Suspendida)] // HU-26.1 E6.
    [InlineData(EstadoBeca.Otorgada)]
    [InlineData(EstadoBeca.Inactiva)]
    [InlineData(EstadoBeca.Revocada)]
    public void HU26_1_E6_BecaNoActivaConVentanaAbierta_NoSeRegistra(EstadoBeca estado)
    {
        var beca = FabricaBecasPrueba.Crear(estado);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => Solicitar(beca, VentanaRenovacionTests.Ventana(), El05Dic));

        Assert.Equal("Solo puedes solicitar la renovación con una beca activa.", ex.Message);
        Assert.Equal("BECA_NO_ACTIVA", ex.Codigo);
        Assert.Empty(beca.SolicitudesRenovacion);
    }

    [Fact]
    public void HU26_1_E9_VentanaDeOtroPrograma_NoSeRegistra()
    {
        var becaSalud = FabricaBecasPrueba.Crear(programaId: Guid.NewGuid());

        var ex = Assert.Throws<ExcepcionDeDominio>(() => Solicitar(becaSalud, VentanaRenovacionTests.Ventana(), El05Dic));

        Assert.Equal("VENTANA_DE_OTRO_PROGRAMA", ex.Codigo);
        Assert.Empty(becaSalud.SolicitudesRenovacion);
    }

    [Fact]
    public void SegundaSolicitudDelMismoPeriodo_SeRechaza()
    {
        var beca = FabricaBecasPrueba.Crear();
        var ventana = VentanaRenovacionTests.Ventana();
        Solicitar(beca, ventana, El05Dic);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => Solicitar(beca, ventana, El05Dic.AddHours(1)));

        Assert.Equal("SOLICITUD_RENOVACION_DUPLICADA", ex.Codigo);
        Assert.Single(beca.SolicitudesRenovacion);
    }

    [Fact]
    public void ValidarSolicitud_NoCambiaLaBeca()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        beca.ValidarSolicitudRenovacion(VentanaRenovacionTests.Ventana(), El05Dic);

        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.SolicitudesRenovacion);
        Assert.Empty(beca.EventosPendientes);
    }
}
