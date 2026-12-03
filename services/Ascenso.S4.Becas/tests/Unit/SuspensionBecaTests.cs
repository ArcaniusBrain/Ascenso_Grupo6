using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Reglas de dominio de la suspensión y la reanudación de una beca (RF-21: HU-21.1, HU-21.2).</summary>
public sealed class SuspensionBecaTests
{
    private static readonly DateTimeOffset Ahora = FabricaBecasPrueba.Ahora;

    // ── HU-21.1 ──────────────────────────────────────────────────────────────

    [Fact]
    public void HU21_1_E1_SuspensionConFechaDeRevision_QuedaSuspendidaConMotivoYFecha()
    {
        var beca = FabricaBecasPrueba.Crear();
        var versionInicial = beca.Version;

        var suspension = beca.Suspender(
            "Constancia de matrícula pendiente",
            "Entregar la constancia de matrícula",
            new DateOnly(2026, 11, 15),
            indefinida: false,
            Ahora);

        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.Same(suspension, beca.SuspensionVigente);
        Assert.Equal(TipoSuspension.Suspension, suspension.Tipo);
        Assert.Equal("Constancia de matrícula pendiente", suspension.Motivo.Texto);
        Assert.Equal("Entregar la constancia de matrícula", suspension.AccionRequerida);
        Assert.Equal(new DateOnly(2026, 11, 15), suspension.FechaRevision);
        Assert.Equal(Ahora, suspension.InicioUtc);
        Assert.Equal(versionInicial + 1, beca.Version);

        var evento = Assert.IsType<BecaSuspendida>(Assert.Single(beca.EventosPendientes));
        Assert.Equal("Constancia de matrícula pendiente", evento.Motivo);
        Assert.Equal(new DateOnly(2026, 11, 15), evento.FechaRevision);
    }

    [Fact]
    public void HU21_1_E5_SuspensionIndefinida_NoTieneFechaDeRevision()
    {
        var beca = FabricaBecasPrueba.Crear();

        var suspension = beca.Suspender("Documentación incompleta", "Completar la documentación", null, indefinida: true, Ahora);

        Assert.True(suspension.EsIndefinida);
        Assert.Null(suspension.FechaRevision);
        Assert.Null(Assert.IsType<BecaSuspendida>(Assert.Single(beca.EventosPendientes)).FechaRevision);
    }

    [Fact]
    public void HU21_1_E2_FaltaLaFechaDeRevision_LaBecaSigueActiva()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", null, indefinida: false, Ahora));

        Assert.Equal("Indica una fecha de revisión o marca la suspensión como indefinida.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Empty(beca.Suspensiones);
        Assert.Equal(0, beca.Version);
    }

    [Fact]
    public void HU21_1_FA2_FechaDeRevisionYMarcaIndefinidaALaVez_SeRechaza()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2026, 11, 15), indefinida: true, Ahora));

        Assert.Equal(MensajesBeca.FechaRevisionOIndefinida, ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void HU21_1_E9_FaltaElMotivo_NoPermiteConfirmar(string? motivo)
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Suspender(motivo, "Entregar la constancia", new DateOnly(2026, 11, 15), indefinida: false, Ahora));

        Assert.Equal("Debes indicar el motivo de la suspensión.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
    }

    [Fact]
    public void HU21_1_FaltaLaAccionRequerida_NoPermiteConfirmar()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Suspender("Constancia de matrícula pendiente", " ", new DateOnly(2026, 11, 15), indefinida: false, Ahora));

        Assert.Equal(MensajesBeca.AccionRequeridaObligatoria, ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
    }

    [Theory]
    [InlineData(EstadoBeca.Otorgada)]
    [InlineData(EstadoBeca.Renovada)]
    [InlineData(EstadoBeca.Inactiva)]
    [InlineData(EstadoBeca.Concluida)]
    [InlineData(EstadoBeca.Revocada)]
    public void HU21_1_E4_BecaQueNoEstaActiva_NoSePuedeSuspender(EstadoBeca estado)
    {
        var beca = FabricaBecasPrueba.Crear(estado);

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Suspender);
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Suspender("Motivo válido", "Acción", new DateOnly(2026, 11, 15), indefinida: false, Ahora));

        Assert.False(accion.Disponible);
        Assert.Equal("BECA_NO_ACTIVA", ex.Codigo);
        Assert.Equal(estado, beca.Estado);
    }

    [Fact]
    public void HU21_1_E8_BecaYaSuspendida_ConservaMotivoYFechaOriginales()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var original = beca.SuspensionVigente!;

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Suspender);
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.Suspender("Otro motivo", "Otra acción", new DateOnly(2026, 12, 1), indefinida: false, Ahora));

        Assert.False(accion.Disponible);
        Assert.Equal(MensajesBeca.BecaYaSuspendida, accion.MotivoNoDisponible);
        Assert.Equal("BECA_YA_SUSPENDIDA", ex.Codigo);
        Assert.Single(beca.Suspensiones);
        Assert.Equal("Constancia de matrícula pendiente", beca.SuspensionVigente!.Motivo.Texto);
        Assert.Equal(new DateOnly(2026, 11, 15), original.FechaRevision);
    }

    [Fact]
    public void HU21_1_E1_BecaActiva_OfreceSuspenderYNoReanudar()
    {
        var acciones = FabricaBecasPrueba.Crear().AccionesDisponibles();

        Assert.True(acciones.Single(a => a.Accion == AccionBeca.Suspender).Disponible);
        Assert.False(acciones.Single(a => a.Accion == AccionBeca.Reanudar).Disponible);
    }

    [Fact]
    public void HU21_1_E3_DesembolsosEnPausa_MientrasLaBecaEstaSuspendida()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        var ex = Assert.Throws<ExcepcionDeDominio>(beca.ExigirDesembolsosNoPausados);

        Assert.True(beca.DesembolsosEnPausa);
        Assert.Equal("La beca está suspendida. Sus desembolsos están en pausa.", ex.Message);
        Assert.Equal("BECA_SUSPENDIDA", ex.Codigo);
    }

    [Fact]
    public void HU21_1_E7_SuspensionSimultaneaConDesembolso_CambiaLaVersionYBloqueaElDesembolso()
    {
        // La confirmación del desembolso leyó la beca Activa en la versión v; la suspensión la deja en v+1.
        // Al guardar, la confirmación choca por Version (concurrencia optimista) y, al reintentar, la regla la rechaza.
        var beca = FabricaBecasPrueba.Crear();
        var versionLeidaPorLaConfirmacion = beca.Version;
        beca.ExigirDesembolsosNoPausados();

        beca.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2026, 11, 15), indefinida: false, Ahora);

        Assert.NotEqual(versionLeidaPorLaConfirmacion, beca.Version);
        var ex = Assert.Throws<ExcepcionDeDominio>(beca.ExigirDesembolsosNoPausados);
        Assert.Equal(MensajesBeca.DesembolsosEnPausa, ex.Message);
    }

    // ── HU-21.2 ──────────────────────────────────────────────────────────────

    [Fact]
    public void HU21_2_E1_ReanudacionConJustificacion_QuedaActivaYConservaLaSuspensionPrevia()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        var version = beca.Version;
        var fin = FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10);

        var cerrada = beca.Reanudar("Constancia entregada el 10/11/2026", fin);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Null(beca.SuspensionVigente);
        Assert.NotNull(cerrada);
        Assert.Equal(fin, cerrada!.FinUtc);
        Assert.Equal("Constancia de matrícula pendiente", cerrada.Motivo.Texto);
        Assert.Equal(new DateOnly(2026, 11, 15), cerrada.FechaRevision);
        Assert.Single(beca.Suspensiones);
        Assert.Equal(version + 1, beca.Version);
        Assert.IsType<BecaReanudada>(Assert.Single(beca.EventosPendientes));
    }

    [Fact]
    public void HU21_2_E7_DesembolsoVencidoDuranteLaSuspension_DejaDeEstarEnPausaAlReanudar()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        Assert.True(beca.DesembolsosEnPausa);

        beca.Reanudar("Constancia entregada el 10/11/2026", FabricaBecasPrueba.EnCaracas(2026, 11, 10, 10));

        Assert.False(beca.DesembolsosEnPausa);
        beca.ExigirDesembolsosNoPausados();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void HU21_2_E2_SinJustificacion_LaBecaSigueSuspendida(string? justificacion)
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.Reanudar(justificacion, Ahora));

        Assert.Equal("Debes justificar la reanudación.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.NotNull(beca.SuspensionVigente);
    }

    [Fact]
    public void HU21_2_E3_BecaEnPausa_NoOfreceReanudarYRemiteALaReactivacion()
    {
        var beca = FabricaBecasPrueba.EnPausa();

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Reanudar);
        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.Reanudar("Justificación válida", Ahora));

        Assert.False(accion.Disponible);
        Assert.Equal(MensajesBeca.BecaEnPausa, accion.MotivoNoDisponible);
        Assert.Equal("BECA_EN_PAUSA", ex.Codigo);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
    }

    [Fact]
    public void HU21_2_E4_BecaRevocada_NoOfreceReanudar()
    {
        var beca = FabricaBecasPrueba.Crear(EstadoBeca.Revocada);

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Reanudar);
        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.Reanudar("Justificación válida", Ahora));

        Assert.False(accion.Disponible);
        Assert.Equal("BECA_ESTADO_FINAL", ex.Codigo);
        Assert.Equal(EstadoBeca.Revocada, beca.Estado);
    }

    [Fact]
    public void HU21_2_E5_BecaConcluida_NoOfreceReanudarEIndicaQueNoSeReactiva()
    {
        var beca = FabricaBecasPrueba.Crear(EstadoBeca.Concluida);

        var accion = beca.AccionesDisponibles().Single(a => a.Accion == AccionBeca.Reanudar);

        Assert.False(accion.Disponible);
        Assert.Equal("Una beca concluida no se reactiva.", accion.MotivoNoDisponible);
        Assert.Throws<ExcepcionDeDominio>(() => beca.Reanudar("Justificación válida", Ahora));
    }

    [Fact]
    public void HU21_2_E6_SegundaReanudacion_IndicaQueLaBecaYaNoEstaSuspendida()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        beca.Reanudar("Constancia entregada", Ahora);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.Reanudar("Constancia entregada", Ahora));

        Assert.Equal("BECA_NO_SUSPENDIDA", ex.Codigo);
        Assert.Equal(MensajesBeca.BecaYaNoSuspendida, ex.Message);
        Assert.Single(beca.Suspensiones);
    }

    [Fact]
    public void SuspenderDeNuevoTrasReanudar_ConservaElHistorialDeSuspensiones()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();
        beca.Reanudar("Constancia entregada", Ahora);

        beca.Suspender("Nuevo motivo", "Nueva acción", null, indefinida: true, Ahora.AddDays(30));

        Assert.Equal(2, beca.Suspensiones.Count);
        Assert.Equal("Nuevo motivo", beca.SuspensionVigente!.Motivo.Texto);
    }

    [Fact]
    public void TransicionesBeca_ReflejanLaMaquinaDeEstadosDelDdd()
    {
        Assert.True(TransicionesBeca.Permite(EstadoBeca.Activa, EstadoBeca.Suspendida));
        Assert.True(TransicionesBeca.Permite(EstadoBeca.Suspendida, EstadoBeca.Activa));
        Assert.False(TransicionesBeca.Permite(EstadoBeca.Otorgada, EstadoBeca.Suspendida));
        Assert.False(TransicionesBeca.Permite(EstadoBeca.Revocada, EstadoBeca.Activa));
        Assert.False(TransicionesBeca.Permite(EstadoBeca.Concluida, EstadoBeca.Activa));
        Assert.True(TransicionesBeca.EsFinal(EstadoBeca.Revocada));
        Assert.True(TransicionesBeca.EsFinal(EstadoBeca.Concluida));
    }
}
