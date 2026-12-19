using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Inactivación al cierre de la ventana y excepción del programa (RF-26, HU-26.2, R38, R27).</summary>
public sealed class InactivacionPorNoRenovacionTests
{
    private static readonly CodigoPeriodo Periodo = new("2027-1");
    private static readonly DateTimeOffset TrasCierre = FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 5);
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");

    [Fact]
    public void HU26_2_E4_BecaSinSolicitud_QuedaInactivaConLaJustificacionDeLaHu()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        var resultado = beca.InactivarPorNoRenovacion(Periodo, TrasCierre);

        Assert.NotNull(resultado);
        Assert.Equal(MotivoInactivacionRenovacion.SinSolicitud, resultado!.Motivo);
        Assert.Equal("No solicitó la renovación dentro de la ventana", resultado.Justificacion);
        Assert.Equal(EstadoBeca.Inactiva, beca.Estado);
        Assert.Equal(version + 1, beca.Version);
        var evento = Assert.IsType<BecaInactivada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal("No solicitó la renovación dentro de la ventana", evento.Motivo);
    }

    [Fact]
    public void RechazoResueltoAntesDelCierre_LaBecaQuedaInactiva()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        beca.RechazarRenovacion(solicitud.Id, "No se renueva", Coordinador, Guid.NewGuid(), TrasCierre.AddDays(-1));

        var resultado = beca.InactivarPorNoRenovacion(Periodo, TrasCierre);

        Assert.Equal(MotivoInactivacionRenovacion.RenovacionRechazada, resultado!.Motivo);
        Assert.Equal("Renovación rechazada para 2027-1", resultado.Justificacion);
        Assert.Equal(EstadoBeca.Inactiva, beca.Estado);
    }

    [Fact]
    public void SolicitudPendienteAlCerrarLaVentana_LaBecaSigueActiva()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        var version = beca.Version;

        Assert.Null(beca.InactivarPorNoRenovacion(Periodo, TrasCierre));
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.True(solicitud.EstaPendiente);
        Assert.Equal(version, beca.Version);
    }

    [Fact]
    public void HU26_2_E5_ConExcepcion_LaBecaSigueActiva()
    {
        var beca = FabricaBecasPrueba.Crear();
        var excepcion = beca.RegistrarExcepcionRenovacion(Periodo, "El programa exceptúa a quien cursa pasantía", Coordinador, TrasCierre.AddDays(-2));

        Assert.Equal("El programa exceptúa a quien cursa pasantía", excepcion.Justificacion.Texto);
        Assert.Null(beca.InactivarPorNoRenovacion(Periodo, TrasCierre));
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
    }

    [Fact]
    public void Idempotencia_UnaBecaYaInactivaNoSeVuelveAMarcar()
    {
        var beca = FabricaBecasPrueba.Crear();
        beca.InactivarPorNoRenovacion(Periodo, TrasCierre);
        beca.LimpiarEventos();
        var version = beca.Version;

        Assert.Null(beca.InactivarPorNoRenovacion(Periodo, TrasCierre));
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.EventosPendientes);
    }

    [Theory]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Otorgada)]
    [InlineData(EstadoBeca.Renovada)]
    public void BecasQueNoEstanActivas_NoSeTocan(EstadoBeca estado)
    {
        var beca = FabricaBecasPrueba.Crear(estado);

        Assert.Null(beca.InactivarPorNoRenovacion(Periodo, TrasCierre));
        Assert.Equal(estado, beca.Estado);
    }

    [Fact]
    public void BecaQueYaTieneTramoParaElPeriodo_NoSeInactiva()
    {
        // Por ejemplo, otorgada para 2027-1: no tiene nada que renovar en ese periodo.
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), FabricaBecasPrueba.ProgramaIngenieria, Guid.NewGuid(), EstadoBeca.Activa,
            Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), Periodo, new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);

        Assert.Null(beca.InactivarPorNoRenovacion(Periodo, TrasCierre));
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void HU26_2_E12_ExcepcionSinJustificacion(string? justificacion)
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarExcepcionRenovacion(Periodo, justificacion, Coordinador, TrasCierre));

        Assert.Equal("Justifica la excepción.", ex.Message);
        Assert.Empty(beca.ExcepcionesRenovacion);
    }

    [Fact]
    public void ExcepcionSobreUnaBecaYaInactiva_NoAplica()
    {
        var beca = FabricaBecasPrueba.Crear(EstadoBeca.Inactiva);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarExcepcionRenovacion(Periodo, "Excepción", Coordinador, TrasCierre));

        Assert.Equal("EXCEPCION_RENOVACION_NO_APLICA", ex.Codigo);
    }

    [Fact]
    public void ExcepcionDuplicadaOConSolicitud_NoAplica()
    {
        var beca = FabricaBecasPrueba.Crear();
        beca.RegistrarExcepcionRenovacion(Periodo, "Excepción", Coordinador, TrasCierre);
        var (conSolicitud, _) = ResolucionRenovacionTests.BecaConSolicitud();

        var duplicada = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarExcepcionRenovacion(Periodo, "Otra", Coordinador, TrasCierre));
        var solicitada = Assert.Throws<ExcepcionDeDominio>(() => conSolicitud.RegistrarExcepcionRenovacion(Periodo, "Otra", Coordinador, TrasCierre));

        Assert.Equal("EXCEPCION_RENOVACION_NO_APLICA", duplicada.Codigo);
        Assert.Equal("EXCEPCION_RENOVACION_NO_APLICA", solicitada.Codigo);
    }

    [Fact]
    public void VentanaMarcaElCierreCompletadoSoloDespuesDeLas2359DelDiaDeCierre()
    {
        var ventana = VentanaRenovacionTests.Ventana();

        Assert.Throws<ExcepcionDeDominio>(() => ventana.MarcarCierreCompletado(FabricaBecasPrueba.EnCaracas(2026, 12, 15, 23, 59)));
        ventana.MarcarCierreCompletado(FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 0));

        Assert.Equal(FabricaBecasPrueba.EnCaracas(2026, 12, 16, 0, 0), ventana.CierreCompletadoUtc);
    }
}
