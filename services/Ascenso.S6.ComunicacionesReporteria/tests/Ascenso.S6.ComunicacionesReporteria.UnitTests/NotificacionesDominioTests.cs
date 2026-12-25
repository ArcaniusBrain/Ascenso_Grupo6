using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.UnitTests;

public sealed class NotificacionesDominioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 1, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HU29_1_Escenario1_OfertaConEnlaceYFechaUtc4()
    {
        var ofertaId = Guid.NewGuid();
        var plantilla = GeneradorPlantillaNotificacion.GenerarOfertaEmitida(
            "María",
            "Becas Ingeniería",
            ofertaId,
            new DateOnly(2027, 1, 10));

        Assert.Equal($"/ofertas/{ofertaId}", plantilla.EnlaceDirecto);
        Assert.Contains($"/ofertas/{ofertaId}", plantilla.Cuerpo);
        Assert.Contains("hasta las 23:59 (UTC-4) del 10/01/2027", plantilla.Cuerpo);
        Assert.Contains("aceptarla o rechazarla", plantilla.Cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HU29_1_Escenario2_DesembolsoSinAccion()
    {
        var plantilla = GeneradorPlantillaNotificacion.GenerarDesembolsoConfirmado("Pedro", 500m, "USD");

        Assert.Contains("500", plantilla.Cuerpo);
        Assert.Contains(GeneradorPlantillaNotificacion.MensajeSinAccion, plantilla.Cuerpo);
    }

    [Fact]
    public void HU29_1_Escenario3_PostulacionRecibidaSinPii()
    {
        var plantilla = GeneradorPlantillaNotificacion.GenerarPostulacionRecibida(
            "María",
            "Becas Ingeniería 2026-2");

        Assert.Contains("Becas Ingeniería 2026-2", plantilla.Asunto);
        Assert.Contains("Becas Ingeniería 2026-2", plantilla.Cuerpo);
        Assert.False(PoliticaPrivacidadNotificacion.ContieneDatosProhibidos(
            plantilla,
            ["ingreso", "composición familiar", "V-20111222", "450.37"]));
    }

    [Fact]
    public void HU29_1_Escenario4_ActivarCanalAdicional()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);
        Assert.Equal([CanalNotificacionTipo.Correo], config.ObtenerCanalesActivos());
        Assert.Equal(0, config.Version);

        config.ActualizarCanales(true, [CanalNotificacionTipo.Sms], Ahora.AddMinutes(5));

        Assert.Equal(1, config.Version);
        Assert.Equal([CanalNotificacionTipo.Correo, CanalNotificacionTipo.Sms], config.ObtenerCanalesActivos());
        Assert.True(config.TieneCanalActivo(CanalNotificacionTipo.Correo));
        Assert.True(config.TieneCanalActivo(CanalNotificacionTipo.Sms));
    }

    [Fact]
    public void HU29_1_Escenario5_NoDesactivarCorreo()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);

        var exActualizar = Assert.Throws<ExcepcionDeDominio>(() =>
            config.ActualizarCanales(false, [CanalNotificacionTipo.Sms], Ahora.AddMinutes(1)));
        Assert.Equal(ConfiguracionNotificacionPrograma.CodigoCorreoCanalMinimo, exActualizar.Codigo);
        Assert.Equal(
            "El correo electrónico es el canal mínimo y no se puede desactivar.",
            exActualizar.Message);

        var exDesactivar = Assert.Throws<ExcepcionDeDominio>(() =>
            config.DesactivarCanal(CanalNotificacionTipo.Correo, Ahora.AddMinutes(2)));
        Assert.Equal(
            "El correo electrónico es el canal mínimo y no se puede desactivar.",
            exDesactivar.Message);
        Assert.Equal(0, config.Version);
    }

    [Fact]
    public void HU29_1_Escenario6_AislamientoOtroPrograma()
    {
        var configIngenieria = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);
        var configSalud = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);

        configIngenieria.ActualizarCanales(true, [CanalNotificacionTipo.Sms], Ahora.AddMinutes(1));

        Assert.Equal([CanalNotificacionTipo.Correo, CanalNotificacionTipo.Sms], configIngenieria.ObtenerCanalesActivos());
        Assert.Equal([CanalNotificacionTipo.Correo], configSalud.ObtenerCanalesActivos());
    }

    [Fact]
    public void HU29_1_Escenario7_CoordinadorOtroPrograma()
    {
        var programaIngenieria = Guid.NewGuid();
        var programaSalud = Guid.NewGuid();
        var carlaId = Guid.NewGuid();

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
                carlaId,
                "COORDINADOR",
                [programaSalud],
                programaIngenieria));

        Assert.Equal(PoliticaAccesoNotificaciones.CodigoAccesoDenegado, ex.Codigo);
        Assert.Equal("No tienes permiso para gestionar este programa.", ex.Message);
    }

    [Fact]
    public void HU29_1_Escenario10_DesactivarCanalAdicional()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);
        config.ActualizarCanales(true, [CanalNotificacionTipo.Sms], Ahora.AddMinutes(1));
        Assert.Equal(1, config.Version);

        config.ActualizarCanales(true, [], Ahora.AddMinutes(2));

        Assert.Equal(2, config.Version);
        Assert.Equal([CanalNotificacionTipo.Correo], config.ObtenerCanalesActivos());
        Assert.False(config.TieneCanalActivo(CanalNotificacionTipo.Sms));
    }

    [Fact]
    public void HU29_1_Escenario11_SuspensionConMotivoYAccion()
    {
        var plantilla = GeneradorPlantillaNotificacion.GenerarBecaSuspendida(
            "Pedro",
            "Constancia de matrícula pendiente",
            "Entregar la constancia de matrícula");

        Assert.Contains("Suspendida", plantilla.Cuerpo);
        Assert.Contains("Constancia de matrícula pendiente", plantilla.Cuerpo);
        Assert.Contains("Entregar la constancia de matrícula", plantilla.Cuerpo);
    }

    [Fact]
    public void HU30_1_Escenario1_ConfigurarDosAnticipaciones()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);

        config.ActualizarDiasAnticipacion([2, 7], Ahora.AddMinutes(1));

        Assert.Equal(1, config.Version);
        Assert.Equal([7, 2], config.DiasAnticipacionRecordatorio);
    }

    [Fact]
    public void HU30_1_Escenario2_RechazarCeroDias()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            config.ActualizarDiasAnticipacion([0], Ahora.AddMinutes(1)));

        Assert.Equal(ConfiguracionNotificacionPrograma.CodigoAnticipacionInvalida, ex.Codigo);
        Assert.Equal("Indica cuántos días antes del vencimiento se envía el recordatorio.", ex.Message);
        Assert.Empty(config.DiasAnticipacionRecordatorio);
        Assert.Equal(0, config.Version);
    }

    [Fact]
    public void HU30_1_Escenario3_CambiarAnticipacion()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);
        config.ActualizarDiasAnticipacion([7, 2], Ahora.AddMinutes(1));

        config.ActualizarDiasAnticipacion([10], Ahora.AddMinutes(2));

        Assert.Equal(2, config.Version);
        Assert.Equal([10], config.DiasAnticipacionRecordatorio);
    }

    [Fact]
    public void HU30_1_Escenario7_RechazarDiasNegativos()
    {
        var config = ConfiguracionNotificacionPrograma.CrearPorDefecto(Guid.NewGuid(), Ahora);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            config.ActualizarDiasAnticipacion([-3], Ahora.AddMinutes(1)));

        Assert.Equal(ConfiguracionNotificacionPrograma.CodigoAnticipacionInvalida, ex.Codigo);
        Assert.Equal("Indica cuántos días antes del vencimiento se envía el recordatorio.", ex.Message);
        Assert.Empty(config.DiasAnticipacionRecordatorio);
    }

    [Fact]
    public void HU30_1_Escenario8_ExcluirPostulacionRetirada()
    {
        var enviar = EvaluadorRecordatoriosDominio.DebeEnviarRecordatorio(
            new DateOnly(2026, 11, 8),
            new DateOnly(2026, 11, 15),
            "Retirada",
            cumplido: false,
            [7, 2],
            out _);

        Assert.False(enviar);
        Assert.True(EvaluadorRecordatoriosDominio.EsEstadoExcluido("NO_ELEGIBLE"));
        Assert.True(EvaluadorRecordatoriosDominio.EsEstadoExcluido("Rechazada"));
        Assert.True(EvaluadorRecordatoriosDominio.EsEstadoExcluido("Concluida"));
    }

    [Fact]
    public void HU30_1_Escenario9_ExcluirBecaRevocada()
    {
        var enviar = EvaluadorRecordatoriosDominio.DebeEnviarRecordatorio(
            new DateOnly(2026, 12, 13),
            new DateOnly(2026, 12, 15),
            "Revocada",
            cumplido: false,
            [7, 2],
            out _);

        Assert.False(enviar);
    }

    [Fact]
    public void HU30_1_Escenario14_PlazoVigenteHasta2359Utc4()
    {
        var fechaLimite = new DateOnly(2027, 2, 20);
        // 20:00 UTC-4 del 20/02/2027 equivale a 00:00 UTC del 21/02/2027
        var momento20HorasUtc4 = new DateTimeOffset(2027, 2, 20, 20, 0, 0, TimeSpan.FromHours(-4)).ToUniversalTime();

        Assert.True(EvaluadorRecordatoriosDominio.EstaPlazoVigente(momento20HorasUtc4, fechaLimite));

        var enviarMismoDia = EvaluadorRecordatoriosDominio.DebeEnviarRecordatorio(
            fechaLimite,
            fechaLimite,
            "Activa",
            cumplido: false,
            [7, 2],
            out var diasRestantes);

        Assert.Equal(0, diasRestantes);
        Assert.False(enviarMismoDia);
    }

    [Fact]
    public void HU30_1_Escenario15_IncluirBecaInactivaReporte()
    {
        var enviar = EvaluadorRecordatoriosDominio.DebeEnviarRecordatorio(
            new DateOnly(2027, 2, 13),
            new DateOnly(2027, 2, 20),
            "Inactiva",
            cumplido: false,
            [7, 2],
            out var diasRestantes);

        Assert.True(enviar);
        Assert.Equal(7, diasRestantes);
    }

    [Fact]
    public void HU30_1_Escenario16_IncluirBecaInactivaRenovacion()
    {
        var enviar = EvaluadorRecordatoriosDominio.DebeEnviarRecordatorio(
            new DateOnly(2027, 6, 13),
            new DateOnly(2027, 6, 15),
            "Inactiva",
            cumplido: false,
            [7, 2],
            out var diasRestantes);

        Assert.True(enviar);
        Assert.Equal(2, diasRestantes);

        var plantilla = GeneradorPlantillaNotificacion.GenerarRecordatorio(
            TipoPlazoRecordatorio.VENTANA_RENOVACION,
            "Ventana de renovación 2027-1",
            new DateOnly(2027, 6, 15),
            diasRestantes);
        Assert.Contains("hasta las 23:59 (UTC-4) del 15/06/2027", plantilla.Cuerpo);
    }

    [Fact]
    public void RegistroEnvio_Transiciones_IncrementanVersion_Y_ControlanReintentos()
    {
        var envio = RegistroEnvio.CrearPendiente(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "maria@ucab.edu.ve",
            "postulacion_recibida",
            0,
            Guid.NewGuid(),
            CanalNotificacionTipo.Correo,
            "Asunto",
            "Cuerpo",
            Ahora);

        Assert.Equal(EstadoEnvio.PENDIENTE, envio.Estado);
        Assert.Equal("POSTULACION_RECIBIDA", envio.Hito);
        Assert.Equal(0, envio.Version);
        Assert.Equal(0, envio.Intentos);

        envio.MarcarFallido("SMTP rechazó el mensaje", Ahora.AddSeconds(5));
        Assert.Equal(EstadoEnvio.FALLIDO, envio.Estado);
        Assert.Equal(1, envio.Version);
        Assert.Equal(1, envio.Intentos);
        Assert.Equal("SMTP rechazó el mensaje", envio.DetalleError);

        envio.PrepararReintento(Ahora.AddSeconds(10));
        Assert.Equal(EstadoEnvio.PENDIENTE, envio.Estado);
        Assert.Equal(2, envio.Version);
        Assert.Equal(2, envio.Intentos);

        envio.MarcarEntregado(Ahora.AddSeconds(15));
        Assert.Equal(EstadoEnvio.ENTREGADO, envio.Estado);
        Assert.Equal(3, envio.Version);
        Assert.Equal(2, envio.Intentos);
        Assert.Null(envio.DetalleError);
        Assert.Equal(Ahora.AddSeconds(15), envio.EntregadoEnUtc);

        Assert.Throws<ExcepcionDeDominio>(() => envio.PrepararReintento(Ahora.AddSeconds(20)));
        Assert.Throws<ExcepcionDeDominio>(() => envio.MarcarFallido("Otro error", Ahora.AddSeconds(20)));
    }
}
