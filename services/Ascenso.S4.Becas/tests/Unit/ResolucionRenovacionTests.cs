using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Aprobación y rechazo de la solicitud de renovación (RF-26, HU-26.2; DDD_v3.3 §15.2, §15.11).</summary>
public sealed class ResolucionRenovacionTests
{
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Ahora = FabricaBecasPrueba.EnCaracas(2026, 12, 20, 10);

    internal static (Beca Beca, SolicitudRenovacion Solicitud) BecaConSolicitud(
        EstadoBeca estadoFinal = EstadoBeca.Activa,
        bool excede = false,
        decimal monto = 1200m)
    {
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), FabricaBecasPrueba.ProgramaIngenieria, Guid.NewGuid(), EstadoBeca.Activa,
            Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(monto, "USD"), OrigenTramo.Oferta)]);

        var solicitud = beca.SolicitarRenovacion(
            Guid.NewGuid(),
            VentanaRenovacionTests.Ventana(),
            new CompromisoRenovacion(new Dinero(monto, "USD"), excede),
            excede ? Guid.NewGuid() : null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            FabricaBecasPrueba.EnCaracas(2026, 12, 5, 10));
        beca.LimpiarEventos();

        if (estadoFinal == EstadoBeca.Revocada)
        {
            beca.Revocar("Incumplimiento grave", incumplimientoGrave: true, Ahora);
            beca.LimpiarEventos();
        }
        else if (estadoFinal == EstadoBeca.Suspendida)
        {
            beca.Suspender("Constancia pendiente", "Entregar la constancia", null, indefinida: true, Ahora);
            beca.LimpiarEventos();
        }

        return (beca, solicitud);
    }

    [Fact]
    public void HU26_2_E1_RenovacionAprobada_PasaDeActivaARenovada()
    {
        var (beca, solicitud) = BecaConSolicitud();
        var version = beca.Version;

        beca.AprobarRenovacion(solicitud.Id, ResultadoCumplimiento.Cumple, "Cumple condiciones y hay fondos", Coordinador, Guid.NewGuid(), Ahora);

        Assert.Equal(EstadoBeca.Renovada, beca.Estado);
        Assert.Equal(EstadoSolicitudRenovacion.Aprobada, solicitud.Estado);
        Assert.Equal("Cumple condiciones y hay fondos", solicitud.JustificacionResolucion);
        Assert.Equal(Coordinador, solicitud.ResueltaPor);
        Assert.Equal(Ahora, solicitud.ResueltaUtc);
        Assert.Equal(version + 1, beca.Version);
        Assert.Contains(beca.EventosPendientes, e => e is RenovacionAprobada);
        Assert.Contains(beca.EventosPendientes, e => e is BecaRenovada);
    }

    [Fact]
    public void HU26_2_E7_ElTramoNuevoLlevaElMontoComprometido()
    {
        var (beca, solicitud) = BecaConSolicitud(monto: 2000m, excede: true);

        beca.AprobarRenovacion(solicitud.Id, ResultadoCumplimiento.Cumple, "Cumple condiciones", Coordinador, Guid.NewGuid(), Ahora);

        var tramo = Assert.Single(beca.Tramos, t => t.Periodo.Valor == "2027-1");
        Assert.Equal(OrigenTramo.Renovacion, tramo.Origen);
        Assert.Equal(new Dinero(2000m, "USD"), tramo.MontoAprobado);
    }

    [Theory]
    [InlineData(ResultadoCumplimiento.NoCumple)] // HU-26.2 E2.
    [InlineData(null)]                            // Sin evaluación de cumplimiento.
    public void HU26_2_E2_SinEvaluacionFavorable_NoSeAprueba(ResultadoCumplimiento? resultado)
    {
        var (beca, solicitud) = BecaConSolicitud();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.AprobarRenovacion(solicitud.Id, resultado, "Intento", Coordinador, Guid.NewGuid(), Ahora));

        Assert.Equal("El becario no tiene una evaluación de cumplimiento favorable.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.True(solicitud.EstaPendiente);
    }

    [Theory]
    [InlineData(EstadoBeca.Revocada)]   // HU-26.2 E8.
    [InlineData(EstadoBeca.Suspendida)] // HU-26.2 FA-6.
    public void HU26_2_E8_BecaQueYaNoEstaActiva_NoSeRenuevaAunqueCumpla(EstadoBeca estado)
    {
        var (beca, solicitud) = BecaConSolicitud(estado);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.AprobarRenovacion(solicitud.Id, ResultadoCumplimiento.Cumple, "Cumple", Coordinador, Guid.NewGuid(), Ahora));

        Assert.Equal("BECA_NO_ACTIVA_PARA_RENOVAR", ex.Codigo);
        Assert.Equal(estado, beca.Estado);
    }

    [Fact]
    public void HU26_2_E13_RenovacionRechazada_LaBecaSigueActiva()
    {
        var (beca, solicitud) = BecaConSolicitud(excede: true);

        beca.RechazarRenovacion(solicitud.Id, "El becario concluye su carrera en 2026-2", Coordinador, Guid.NewGuid(), Ahora);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(EstadoSolicitudRenovacion.Rechazada, solicitud.Estado);
        Assert.Equal("El becario concluye su carrera en 2026-2", solicitud.JustificacionResolucion);
        var evento = Assert.IsType<RenovacionRechazada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(solicitud.ReservaId, evento.ReservaId);
    }

    [Fact]
    public void RechazoSobreUnaBecaRevocada_NoCambiaSuEstado()
    {
        var (beca, solicitud) = BecaConSolicitud(EstadoBeca.Revocada);

        beca.RechazarRenovacion(solicitud.Id, "La beca fue revocada", Coordinador, Guid.NewGuid(), Ahora);

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Equal(EstadoSolicitudRenovacion.Rechazada, solicitud.Estado);
    }

    [Fact]
    public void UnaSolicitudResuelta_NoSeResuelveDeNuevo()
    {
        var (beca, solicitud) = BecaConSolicitud();
        beca.RechazarRenovacion(solicitud.Id, "Rechazo", Coordinador, Guid.NewGuid(), Ahora);

        var aprobar = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.AprobarRenovacion(solicitud.Id, ResultadoCumplimiento.Cumple, "Cumple", Coordinador, Guid.NewGuid(), Ahora));
        var rechazar = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.RechazarRenovacion(solicitud.Id, "Otra vez", Coordinador, Guid.NewGuid(), Ahora));

        Assert.Equal("SOLICITUD_YA_RESUELTA", aprobar.Codigo);
        Assert.Equal("SOLICITUD_YA_RESUELTA", rechazar.Codigo);
    }

    [Fact]
    public void ResolverSinJustificacion_SeRechaza()
    {
        var (beca, solicitud) = BecaConSolicitud();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.RechazarRenovacion(solicitud.Id, "  ", Coordinador, Guid.NewGuid(), Ahora));

        Assert.Equal("JUSTIFICACION_INVALIDA", ex.Codigo);
        Assert.True(solicitud.EstaPendiente);
    }
}
