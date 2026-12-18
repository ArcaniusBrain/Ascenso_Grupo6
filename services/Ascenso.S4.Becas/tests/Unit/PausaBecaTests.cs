using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>Reglas de dominio de la pausa de la beca (RF-27: HU-27.1, HU-27.2).</summary>
public sealed class PausaBecaTests
{
    private static readonly Guid Becario = Guid.NewGuid();
    private static readonly Guid Coordinador = Guid.NewGuid();

    /// <summary>01/12/2026 09:00 UTC-4: con 3 meses la pausa vence el 01/03/2027 (HU-27.2 E7).</summary>
    private static readonly DateTimeOffset Aprobacion = FabricaBecasPrueba.EnCaracas(2026, 12, 1, 9);

    // ── HU-27.1 · Solicitud ─────────────────────────────────────────────────

    [Fact]
    public void HU27_1_E1_SolicitudValida_QuedaPendienteYLaBecaSigueActiva()
    {
        var beca = FabricaBecasPrueba.Crear();
        var version = beca.Version;

        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, "Reposo médico", 4, Becario, Aprobacion);

        Assert.Equal(EstadoSolicitudPausa.Pendiente, solicitud.Estado);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(3, solicitud.DuracionMeses);
        Assert.Equal(Becario, solicitud.SolicitanteUsuarioId);
        Assert.Single(beca.SolicitudesPausa);
        Assert.Equal(version + 1, beca.Version);
        Assert.IsType<PausaSolicitada>(Assert.Single(beca.EventosPendientes));
    }

    [Fact]
    public void HU27_1_E2_SuperaLaDuracionMaxima_NoSeRegistra()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 6, null, 4, Becario, Aprobacion));

        Assert.Equal("La pausa no puede superar la duración máxima del programa (4 meses).", ex.Message);
        Assert.Empty(beca.SolicitudesPausa);
    }

    [Fact]
    public void HU27_1_E3_BecaNoActiva_NoSeRegistra()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(MotivoPausa.RetiroTemporal, 2, null, 4, Becario, Aprobacion));

        Assert.Equal("Solo puedes pedir una pausa con una beca activa.", ex.Message);
        Assert.Empty(beca.SolicitudesPausa);
    }

    [Fact]
    public void HU27_1_E7_DuracionIgualALaMaxima_QuedaPendiente()
    {
        var beca = FabricaBecasPrueba.Crear();

        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 4, null, 4, Becario, Aprobacion);

        Assert.Equal(EstadoSolicitudPausa.Pendiente, solicitud.Estado);
    }

    [Fact]
    public void HU27_1_E8_PausaSobreUnaBecaYaEnPausa_NoSeRegistra()
    {
        var beca = FabricaBecasPrueba.EnPausa();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 1, null, 4, Becario, Aprobacion));

        Assert.Equal("Solo puedes pedir una pausa con una beca activa.", ex.Message);
    }

    [Fact]
    public void HU27_1_E9_MotivoNoSeleccionado_NoSeRegistra()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(null, 3, null, 4, Becario, Aprobacion));

        Assert.Equal("Selecciona el motivo de la pausa.", ex.Message);
        Assert.Empty(beca.SolicitudesPausa);
    }

    [Fact]
    public void C17_D4_ProgramaQueNoPermitePausas_UsaElMensajeDeLaDuracionMaxima()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 1, null, 0, Becario, Aprobacion));

        Assert.Equal("La pausa no puede superar la duración máxima del programa (0 meses).", ex.Message);
    }

    [Fact]
    public void D5_DuracionMaximaNoRecibida_SeRechazaSinAsumirUnValor()
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 1, null, null, Becario, Aprobacion));

        Assert.Equal("PAUSA_SIN_DURACION_MAXIMA", ex.Codigo);
        Assert.Equal(MensajesPausa.DuracionMaximaNoDisponible, ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void D3_DuracionNoPositiva_SeRechaza(int duracion)
    {
        var beca = FabricaBecasPrueba.Crear();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.SolicitarPausa(MotivoPausa.LicenciaMedica, duracion, null, 4, Becario, Aprobacion));

        Assert.Equal("La duración de la pausa debe ser de al menos 1 mes.", ex.Message);
    }

    // ── HU-27.1 · Resolución ────────────────────────────────────────────────

    [Fact]
    public void HU27_1_E4_PausaAprobada_QuedaSuspendidaConMotivoPausaYFechaDeVencimiento()
    {
        var (beca, solicitud) = ConSolicitudPendiente();
        var version = beca.Version;

        var pausa = beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion);

        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.True(beca.EnPausa);
        Assert.Equal(TipoSuspension.Pausa, pausa.Tipo);
        Assert.Equal("Pausa", pausa.Motivo.Texto);
        Assert.Equal(new DateOnly(2027, 3, 1), pausa.FechaRevision);
        Assert.Equal(EstadoSolicitudPausa.Aprobada, solicitud.Estado);
        Assert.Equal(pausa.Id, solicitud.SuspensionId);
        Assert.Equal("Constancia médica recibida", solicitud.JustificacionResolucion);
        Assert.Equal(Coordinador, solicitud.ResueltaPorUsuarioId);
        Assert.Equal(version + 1, beca.Version);
        Assert.IsType<BecaSuspendida>(Assert.Single(beca.EventosPendientes));
    }

    [Fact]
    public void HU27_1_E5_DesembolsosDetenidos_LaBecaNoFiguraComoConcluida()
    {
        var beca = BecaActivaConDesembolsos(new DateOnly(2027, 1, 15), new DateOnly(2027, 4, 15));
        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, null, 4, Becario, Aprobacion);
        beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion);

        var dentro = beca.Desembolsos.Single(d => d.FechaPrevista == new DateOnly(2027, 1, 15));
        var fuera = beca.Desembolsos.Single(d => d.FechaPrevista == new DateOnly(2027, 4, 15));
        Assert.Equal(EstadoDesembolso.Aplazado, dentro.Estado);
        Assert.Equal(EstadoDesembolso.Programado, fuera.Estado);

        var ex = Assert.Throws<ExcepcionDeDominio>(() => beca.RegistrarPago(
            fuera.Id,
            new DateOnly(2027, 4, 15),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            Guid.NewGuid(),
            "Ana Finanzas",
            Aprobacion));

        Assert.Equal("La beca está suspendida. Sus desembolsos están en pausa.", ex.Message);
        Assert.NotEqual(EstadoBeca.Concluida, beca.Estado);
    }

    [Fact]
    public void HU27_1_E6_PausaRechazada_LaBecaSigueActiva()
    {
        var (beca, solicitud) = ConSolicitudPendiente();

        beca.RechazarPausa(solicitud.Id, "No presenta autorización de la universidad", Coordinador, Aprobacion);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(EstadoSolicitudPausa.Rechazada, solicitud.Estado);
        Assert.Null(beca.SuspensionVigente);
        Assert.IsType<PausaRechazada>(Assert.Single(beca.EventosPendientes));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HU27_1_E10_DecisionSinJustificacion_NoSeRegistra(bool aprobar)
    {
        var (beca, solicitud) = ConSolicitudPendiente();
        var version = beca.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
        {
            if (aprobar)
            {
                beca.AprobarPausa(solicitud.Id, "  ", Coordinador, Aprobacion);
            }
            else
            {
                beca.RechazarPausa(solicitud.Id, null, Coordinador, Aprobacion);
            }
        });

        Assert.Equal("Justifica la decisión sobre la pausa.", ex.Message);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Equal(EstadoSolicitudPausa.Pendiente, solicitud.Estado);
        Assert.Equal(version, beca.Version);
    }

    [Fact]
    public void HU27_1_E11_LaBecaDejaDeEstarActivaMientrasLaSolicitudEstaPendiente_NoSeAplicaLaPausa()
    {
        var (beca, solicitud) = ConSolicitudPendiente();
        beca.Suspender("Constancia de matrícula pendiente", "Entregar la constancia", new DateOnly(2027, 1, 10), false, Aprobacion);
        var vigente = beca.SuspensionVigente;

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion));

        Assert.Equal("La beca ya no está activa. No se puede aplicar la pausa.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.Same(vigente, beca.SuspensionVigente);
        Assert.Equal(TipoSuspension.Suspension, vigente!.Tipo);
        Assert.Equal(EstadoSolicitudPausa.Pendiente, solicitud.Estado);
    }

    [Fact]
    public void SolicitudYaResuelta_NoSeVuelveAResolver()
    {
        var (beca, solicitud) = ConSolicitudPendiente();
        beca.RechazarPausa(solicitud.Id, "No presenta autorización de la universidad", Coordinador, Aprobacion);

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion));

        Assert.Equal("SOLICITUD_PAUSA_YA_RESUELTA", ex.Codigo);
        Assert.Equal(EstadoSolicitudPausa.Rechazada, solicitud.Estado);
    }

    // ── HU-27.2 · Reactivación ──────────────────────────────────────────────

    [Fact]
    public void HU27_2_E1_ReactivacionTrasVerificar_QuedaActiva()
    {
        var beca = EnPausaAprobada();
        var version = beca.Version;
        var reactivacion = FabricaBecasPrueba.EnCaracas(2027, 3, 1, 10);

        var resultado = beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito en 2027-1", reactivacion);

        Assert.True(resultado.Reactivada);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Null(beca.SuspensionVigente);
        Assert.Equal(reactivacion, resultado.Pausa.FinUtc);
        Assert.Equal("Pausa", resultado.Pausa.Motivo.Texto);
        Assert.Equal(version + 1, beca.Version);
        Assert.IsType<BecaReactivadaTrasPausa>(Assert.Single(beca.EventosPendientes));
    }

    [Fact]
    public void HU27_2_E2_SinVerificacion_LaBecaSigueSuspendida()
    {
        var beca = EnPausaAprobada();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.ReactivarTrasPausa(null, "Reinscrito en 2027-1", Aprobacion));

        Assert.Equal("Debes verificar el estatus académico antes de reactivar.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
    }

    [Fact]
    public void HU27_2_VerificacionSinJustificacion_LaBecaSigueSuspendida()
    {
        var beca = EnPausaAprobada();
        var version = beca.Version;

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, " ", Aprobacion));

        Assert.Equal("Justifica la decisión sobre la pausa.", ex.Message);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.Equal(version, beca.Version);
    }

    [Fact]
    public void HU27_2_E3_VerificacionNoFavorable_LaBecaSigueSuspendida()
    {
        var beca = EnPausaAprobada();
        var version = beca.Version;

        var resultado = beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.NoFavorable, "Sin matrícula vigente", Aprobacion);

        Assert.False(resultado.Reactivada);
        Assert.Equal(ResultadoVerificacionAcademica.NoFavorable, resultado.Resultado);
        Assert.True(beca.EnPausa);
        Assert.Equal(version, beca.Version);
        Assert.Empty(beca.EventosPendientes);
    }

    [Fact]
    public void HU27_2_E4_SuspensionPorOtroMotivo_NoAdmiteLaReactivacionTrasPausa()
    {
        var beca = FabricaBecasPrueba.SuspendidaConRevision();

        var ex = Assert.Throws<ExcepcionDeDominio>(
            () => beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito", Aprobacion));

        Assert.Equal("PAUSA_NO_VIGENTE", ex.Codigo);
        Assert.False(Accion(beca, AccionBeca.ReactivarTrasPausa).Disponible);
    }

    [Fact]
    public void HU27_2_E5_BecaNoSuspendida_NoAdmiteLaReactivacionTrasPausa()
    {
        var beca = FabricaBecasPrueba.Crear();

        Assert.False(beca.EnPausa);
        Assert.False(Accion(beca, AccionBeca.ReactivarTrasPausa).Disponible);
        Assert.Throws<ExcepcionDeDominio>(
            () => beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito", Aprobacion));
    }

    [Fact]
    public void HU27_2_BecaEnPausa_OfreceReactivarYNoReanudar()
    {
        var beca = EnPausaAprobada();

        Assert.True(Accion(beca, AccionBeca.ReactivarTrasPausa).Disponible);
        var reanudar = Accion(beca, AccionBeca.Reanudar);
        Assert.False(reanudar.Disponible);
        Assert.Equal(MensajesBeca.BecaEnPausa, reanudar.MotivoNoDisponible);
    }

    [Fact]
    public void HU27_2_E6_DesembolsoPosteriorALaReactivacion_PuedeRegistrarse()
    {
        var beca = BecaActivaConDesembolsos(new DateOnly(2027, 3, 5));
        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, null, 4, Becario, Aprobacion);
        beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion);
        beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito en 2027-1", FabricaBecasPrueba.EnCaracas(2027, 3, 1, 10));

        var desembolso = Assert.Single(beca.Desembolsos);
        var pago = beca.RegistrarPago(
            desembolso.Id,
            new DateOnly(2027, 3, 5),
            new Dinero(300m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            Guid.NewGuid(),
            "Ana Finanzas",
            FabricaBecasPrueba.EnCaracas(2027, 3, 5, 9));

        Assert.Equal(EstadoPago.Registrado, pago.Estado);
    }

    [Fact]
    public void AnexoB12_DesembolsoVencidoDuranteLaPausa_SigueAplazadoYElPosteriorVuelveAProgramado()
    {
        var beca = BecaActivaConDesembolsos(new DateOnly(2027, 1, 15), new DateOnly(2027, 2, 20));
        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, null, 4, Becario, Aprobacion);
        beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion);
        Assert.All(beca.Desembolsos, d => Assert.Equal(EstadoDesembolso.Aplazado, d.Estado));

        beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito", FabricaBecasPrueba.EnCaracas(2027, 2, 10, 10));

        Assert.Equal(EstadoDesembolso.Aplazado, beca.Desembolsos.Single(d => d.FechaPrevista == new DateOnly(2027, 1, 15)).Estado);
        Assert.Equal(EstadoDesembolso.Programado, beca.Desembolsos.Single(d => d.FechaPrevista == new DateOnly(2027, 2, 20)).Estado);
    }

    // ── HU-27.2 · Vencimiento ───────────────────────────────────────────────

    [Fact]
    public void HU27_2_E8_AvisoAlLlegarLaFechaDeVencimiento_EnUtcMenos4()
    {
        var beca = EnPausaAprobada();

        Assert.False(beca.RequiereAvisoVencimientoPausa(FabricaBecasPrueba.EnCaracas(2027, 2, 28, 23)));
        Assert.True(beca.RequiereAvisoVencimientoPausa(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 0)));

        var pausa = beca.MarcarAvisoVencimientoPausaEnviado(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 0));

        Assert.NotNull(pausa.AvisoRevisionEnviadoUtc);
        Assert.Equal(EstadoBeca.Suspendida, beca.Estado);
        Assert.IsType<RevisionSuspensionAlcanzada>(Assert.Single(beca.EventosPendientes));
        Assert.False(beca.RequiereAvisoVencimientoPausa(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 5)));
        Assert.Throws<ExcepcionDeDominio>(() => beca.MarcarAvisoVencimientoPausaEnviado(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 5)));
    }

    [Fact]
    public void HU27_2_E7_PausaVencidaSinReactivar_QuedaInactiva()
    {
        var beca = EnPausaAprobada();
        var version = beca.Version;

        Assert.False(beca.PausaVencida(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 23, 59)));
        var fin = FabricaBecasPrueba.EnCaracas(2027, 3, 2, 0);
        Assert.True(beca.PausaVencida(fin));

        var pausa = beca.VencerPausa(fin);

        Assert.Equal(EstadoBeca.Inactiva, beca.Estado);
        Assert.False(beca.EnPausa);
        Assert.Equal(fin, pausa.FinUtc);
        Assert.Equal(version + 1, beca.Version);
        var evento = Assert.IsType<BecaInactivada>(Assert.Single(beca.EventosPendientes));
        Assert.Equal("PAUSA_VENCIDA", evento.Motivo);
        Assert.False(beca.RequiereAvisoVencimientoPausa(fin));
        Assert.Throws<ExcepcionDeDominio>(() => beca.VencerPausa(fin));
        Assert.Throws<ExcepcionDeDominio>(() => beca.ExigirDesembolsosPermitidos());
    }

    [Fact]
    public void HU27_2_ElDiaDelVencimientoTodaviaAdmiteLaReactivacion()
    {
        var beca = EnPausaAprobada();
        var ultimaHora = FabricaBecasPrueba.EnCaracas(2027, 3, 1, 23);

        beca.ReactivarTrasPausa(ResultadoVerificacionAcademica.Favorable, "Reinscrito en 2027-1", ultimaHora);

        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.False(beca.PausaVencida(FabricaBecasPrueba.EnCaracas(2027, 3, 2, 1)));
    }

    [Fact]
    public void HU21_3_ElAvisoDeRevisionDeSuspensionSigueExcluyendoLaPausa()
    {
        var beca = EnPausaAprobada();

        Assert.False(beca.RequiereAvisoRevision(FabricaBecasPrueba.EnCaracas(2027, 3, 1, 1)));
    }

    // ── Auxiliares ──────────────────────────────────────────────────────────

    private static (Beca Beca, SolicitudPausa Solicitud) ConSolicitudPendiente()
    {
        var beca = FabricaBecasPrueba.Crear();
        var solicitud = beca.SolicitarPausa(MotivoPausa.LicenciaMedica, 3, null, 4, Becario, Aprobacion);
        beca.LimpiarEventos();
        return (beca, solicitud);
    }

    /// <summary>Pausa de 3 meses aprobada el 01/12/2026, que vence el 01/03/2027.</summary>
    private static Beca EnPausaAprobada()
    {
        var (beca, solicitud) = ConSolicitudPendiente();
        beca.AprobarPausa(solicitud.Id, "Constancia médica recibida", Coordinador, Aprobacion);
        beca.LimpiarEventos();
        return beca;
    }

    private static Beca BecaActivaConDesembolsos(params DateOnly[] fechas)
    {
        var periodo = new CodigoPeriodo("2027-1");
        return new Beca(
            Guid.NewGuid(),
            Guid.NewGuid(),
            FabricaBecasPrueba.ProgramaIngenieria,
            Guid.NewGuid(),
            EstadoBeca.Activa,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), periodo, new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
            universidadId: FabricaBecasPrueba.UniversidadNorte,
            desembolsos: fechas.Select(f => new Desembolso(
                Guid.NewGuid(),
                periodo,
                f,
                new Dinero(300m, "USD"),
                DestinatarioDesembolso.Becario,
                EstadoDesembolso.Programado)));
    }

    private static AccionBecaDisponible Accion(Beca beca, AccionBeca accion) =>
        beca.AccionesDisponibles().Single(a => a.Accion == accion);
}
