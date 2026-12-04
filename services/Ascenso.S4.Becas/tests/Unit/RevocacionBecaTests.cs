using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Reglas de dominio de la revocación de una beca (RF-22: HU-22.1, HU-22.2).</summary>
public sealed class RevocacionBecaTests
{
    private static readonly DateTimeOffset Ahora = FabricaBecasPrueba.Ahora;

    // ── HU-22.1 ──────────────────────────────────────────────────────────────

    [Fact]
    public void HU22_1_E1_RevocacionDeUnaBecaSuspendida_CierraLaSuspensionYConservaSuMotivo()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var version = beca.Version;

        beca.Revocar("Retiro de la universidad", incumplimientoGrave: false, Ahora.AddDays(5));

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Equal(version + 1, beca.Version);
        Assert.Null(beca.SuspensionVigente);
        var cerrada = Assert.Single(beca.Suspensiones);
        Assert.Equal(Ahora.AddDays(5), cerrada.FinUtc);
        Assert.Equal("Constancia de matrícula pendiente", cerrada.Motivo.Texto);

        var evento = Assert.IsType<BecaRevocada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal("Retiro de la universidad", evento.Motivo);
        Assert.False(evento.IncumplimientoGrave);
    }

    [Fact]
    public void HU22_1_E2_RevocacionDirectaPorIncumplimientoGrave_PasaDeActivaARevocada()
    {
        var beca = FabricaBecasPrueba.Crear();

        beca.Revocar("Incumplimiento grave de las condiciones de la beca", incumplimientoGrave: true, Ahora);

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Empty(beca.Suspensiones);
        Assert.True(Assert.IsType<BecaRevocada>(Assert.Single(beca.EventosPendientes)).IncumplimientoGrave);
    }

    [Fact]
    public void HU22_1_E10_RevocacionDirectaPorIncumplirLaPermanencia()
    {
        var beca = FabricaBecasPrueba.Crear();

        beca.Revocar("Incumplimiento de las condiciones de permanencia", incumplimientoGrave: true, Ahora);

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
    }

    [Fact]
    public void HU22_1_E11_RevocacionDeUnaBecaInactiva_NoExigeIncumplimientoGrave()
    {
        var beca = FabricaBecasPrueba.Crear(EstadoBeca.Inactiva);

        beca.Revocar("La becaria no continuará en el programa", incumplimientoGrave: false, Ahora);

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
    }

    [Fact]
    public void HU22_1_RevocacionDeUnaBecaEnPausa_CierraLaPausa()
    {
        var beca = FabricaBecasPrueba.EnPausa();

        beca.Revocar("Retiro de la universidad", incumplimientoGrave: false, Ahora);

        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
        Assert.Null(beca.SuspensionVigente);
    }

    [Fact]
    public void HU22_1_E4_BecaActivaSinIncumplimientoGrave_NoSeRevoca()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.ValidarRevocacion("Retiro de la universidad", incumplimientoGrave: false));
        Assert.Throws<ExcepcionDeDominio>(() => beca.Revocar("Retiro de la universidad", incumplimientoGrave: false, Ahora));

        Assert.Equal("Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(0, beca.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void HU22_1_E7_FaltaElMotivo(string? motivo)
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.ValidarRevocacion(motivo, incumplimientoGrave: false));

        Assert.Equal("Debes documentar el motivo de la revocación.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
    }

    [Fact]
    public void HU22_1_E5_BecaYaRevocada_NoOfreceRevocarYConservaLaRevocacionOriginal()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        beca.Revocar("Retiro de la universidad", false, Ahora);
        var version = beca.Version;

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Revocar);
        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.Revocar("Otro motivo", true, Ahora.AddDays(1)));

        Assert.False(accion.Disponible);
        Assert.Equal("BECA_ESTADO_FINAL", ex.Codigo);
        Assert.Equal(version, beca.Version);
    }

    [Theory]
    [InlineData(EstadoBeca.Otorgada, "BECA_NO_REVOCABLE")]
    [InlineData(EstadoBeca.Renovada, "BECA_NO_REVOCABLE")]
    [InlineData(EstadoBeca.Concluida, "BECA_ESTADO_FINAL")]
    public void HU22_1_E8_E9_EstadosQueNoAdmitenRevocacion(EstadoBeca estado, string codigo)
    {
        var beca = FabricaBecasPrueba.Crear(estado);

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Revocar);
        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.Revocar("Motivo válido", true, Ahora));

        Assert.False(accion.Disponible);
        Assert.NotNull(accion.MotivoNoDisponible);
        Assert.Equal(codigo, ex.Codigo);
        Assert.Equal(estado, beca.Estado);
        Assert.Empty(beca.EventosPendientes);
    }

    [Theory]
    [InlineData(EstadoBeca.Activa)]
    [InlineData(EstadoBeca.Suspendida)]
    [InlineData(EstadoBeca.Inactiva)]
    public void HU22_1_EstadosRevocables_OfrecenRevocar(EstadoBeca estado)
    {
        var accion = FabricaBecasPrueba.Crear(estado).AccionesDisponibles().Single(a => a.Accion == AccionBeca.Revocar);

        Assert.True(accion.Disponible);
    }

    [Fact]
    public void HU22_1_E6_RevocacionCambiaLaVersion_UnaConfirmacionDePagoLeidaAntesChocaPorConcurrencia()
    {
        var beca = FabricaBecasPrueba.Crear();
        var versionLeidaPorElPago = beca.Version;

        beca.Revocar("Incumplimiento grave", true, Ahora);

        Assert.NotEqual(versionLeidaPorElPago, beca.Version);
    }

    // ── HU-22.2 ──────────────────────────────────────────────────────────────

    [Fact]
    public void HU22_2_E1_FA1_BecaSinDesembolsos_LiberaTodoLoAprobado()
    {
        var beca = FabricaBecasPrueba.Crear();

        var liberado = beca.Revocar("Incumplimiento grave", true, Ahora);

        Assert.Equal(new Dinero(1200m, "USD"), liberado);
        var evento = Assert.IsType<BecaRevocada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(1200m, evento.MontoNoDesembolsado);
        Assert.Equal("USD", evento.Moneda);
    }

    [Fact]
    public void HU22_2_MontoNoDesembolsado_SumaTodosLosTramosAprobados()
    {
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), FabricaBecasPrueba.ProgramaIngenieria, Guid.NewGuid(),
            EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-1"), new Dinero(2000m, "USD"), OrigenTramo.Oferta),
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), OrigenTramo.Renovacion)
            ]);

        Assert.Equal(0m, beca.TotalDesembolsado);
        Assert.Equal(new Dinero(3000m, "USD"), beca.MontoNoDesembolsado());
    }

    [Fact]
    public void HU22_2_MontoNoDesembolsado_SinTramosEsCero()
    {
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), FabricaBecasPrueba.ProgramaIngenieria, Guid.NewGuid(),
            EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual);

        Assert.Equal(Dinero.Cero(), beca.MontoNoDesembolsado());
    }

    [Fact]
    public void HU22_2_E3_BecaRevocada_NoRecibeMasDesembolsos()
    {
        var beca = FabricaBecasPrueba.Crear();
        beca.ExigirDesembolsosPermitidos();

        beca.Revocar("Incumplimiento grave", true, Ahora);

        var ex = Assert.Throws<ExcepcionDeDominio>(beca.ExigirDesembolsosPermitidos);
        Assert.Equal(MensajesBeca.DesembolsosBecaRevocada, ex.Message);
    }

    [Fact]
    public void ExigirDesembolsosPermitidos_IncluyeLaPausaDeRF21()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        var ex = Assert.Throws<ExcepcionDeDominio>(beca.ExigirDesembolsosPermitidos);

        Assert.Equal(MensajesBeca.DesembolsosEnPausa, ex.Message);
    }
}
