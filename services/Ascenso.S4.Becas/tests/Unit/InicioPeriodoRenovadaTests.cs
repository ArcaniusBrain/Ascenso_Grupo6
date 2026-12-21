using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// La beca Renovada vuelve a Activa al marcarse como actual el periodo renovado (HU-38.2, HU-26.2; DDD §15.2,
/// cambio activar-becas-renovadas-al-iniciar-periodo).
/// </summary>
public sealed class InicioPeriodoRenovadaTests
{
    private static readonly CodigoPeriodo PeriodoRenovado = new("2027-1");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Aprobada = FabricaBecasPrueba.EnCaracas(2026, 12, 20, 10);
    private static readonly DateTimeOffset InicioPeriodo = FabricaBecasPrueba.EnCaracas(2027, 1, 18, 9);

    internal static Beca BecaRenovada()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();
        beca.AprobarRenovacion(solicitud.Id, ResultadoCumplimiento.Cumple, "Cumple condiciones", Coordinador, Guid.NewGuid(), Aprobada);
        beca.LimpiarEventos();
        return beca;
    }

    [Fact]
    public void Beca_Renovada_Al_Iniciar_El_Periodo_Pasa_A_Activa()
    {
        var beca = BecaRenovada();
        var version = beca.Version;

        Assert.True(beca.IniciarNuevoPeriodo(PeriodoRenovado, InicioPeriodo));

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(version + 1, beca.Version);
        var evento = Assert.IsType<BecaActivada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(beca.Id, evento.BecaId);
        Assert.Equal("2027-1", evento.CodigoPeriodo);
        Assert.Equal(InicioPeriodo, evento.Fecha);
    }

    [Fact]
    public void Beca_En_Pausa_No_Cambia()
    {
        var (beca, _) = ResolucionRenovacionTests.BecaConSolicitud(EstadoBeca.Suspendida);
        var version = beca.Version;

        Assert.False(beca.IniciarNuevoPeriodo(PeriodoRenovado, InicioPeriodo));

        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.EventosPendientes);
    }

    [Fact]
    public void Renovacion_En_Curso_No_Se_Interrumpe()
    {
        var (beca, solicitud) = ResolucionRenovacionTests.BecaConSolicitud();

        Assert.False(beca.IniciarNuevoPeriodo(PeriodoRenovado, InicioPeriodo));

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.True(solicitud.EstaPendiente);
        Assert.Empty(beca.EventosPendientes);
    }

    [Fact]
    public void Beca_Renovada_Para_Otro_Periodo_No_Cambia()
    {
        var beca = BecaRenovada();

        Assert.False(beca.IniciarNuevoPeriodo(new CodigoPeriodo("2026-2"), InicioPeriodo));
        Assert.False(beca.IniciarNuevoPeriodo(new CodigoPeriodo("2027-2"), InicioPeriodo));

        Assert.Equal(EstadoBeca.Renovada, beca.Estado);
        Assert.Empty(beca.EventosPendientes);
    }

    [Fact]
    public void Marcar_Otra_Vez_El_Mismo_Periodo_No_Repite_El_Cambio()
    {
        var beca = BecaRenovada();
        beca.IniciarNuevoPeriodo(PeriodoRenovado, InicioPeriodo);
        beca.LimpiarEventos();
        var version = beca.Version;

        Assert.False(beca.IniciarNuevoPeriodo(PeriodoRenovado, InicioPeriodo.AddMinutes(5)));

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.EventosPendientes);
    }

    [Fact]
    public void Justificacion_Del_Registro_Automatico_Nombra_El_Periodo()
    {
        Assert.Equal(
            "Inicio del periodo 2027-1: la beca renovada vuelve a estar activa.",
            MensajesBeca.InicioPeriodoRenovado("2027-1"));
    }
}
