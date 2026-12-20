using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas unitarias de dominio 1:1 para Desembolso, Beca.ProgramarDesembolsos y transiciones DDD-09 / R12 (RF-19, HU-19.1).
/// </summary>
public sealed class CalendarioDesembolsosDominioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 9, 15, 14, 0, 0, TimeSpan.FromHours(-4));

    private static Beca CrearBeca(
        EstadoBeca estado = EstadoBeca.Activa,
        ModalidadPago modalidad = ModalidadPago.Mensual,
        decimal montoAprobado = 1800m,
        string periodo = "2026-2",
        IEnumerable<Desembolso>? desembolsos = null)
    {
        var tramo = new TramoBeca(
            Guid.NewGuid(),
            new CodigoPeriodo(periodo),
            new Dinero(montoAprobado, "USD"),
            OrigenTramo.Oferta);

        return new Beca(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            modalidad,
            [tramo],
            universidadId: Guid.NewGuid(),
            desembolsos: desembolsos);
    }

    [Fact]
    public void Desembolso_MontoCeroOIdVacio_RechazaConExcepcionDeDominio()
    {
        var exId = Assert.Throws<ExcepcionDeDominio>(() =>
            new Desembolso(Guid.Empty, new CodigoPeriodo("2026-2"), new DateOnly(2026, 10, 1), new Dinero(100m, "USD"), DestinatarioDesembolso.Becario));
        Assert.Equal("DESEMBOLSO_ID_INVALIDO", exId.Codigo);

        var exMonto = Assert.Throws<ExcepcionDeDominio>(() =>
            new Desembolso(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new DateOnly(2026, 10, 1), new Dinero(0m, "USD"), DestinatarioDesembolso.Becario));
        Assert.Equal("DESEMBOLSO_MONTO_INVALIDO", exMonto.Codigo);
        Assert.Equal(MensajesBeca.MontoDesembolsoPositivo, exMonto.Message);
    }

    [Fact]
    public void ProgramarDesembolsos_MensualAlBecario_GuardaSeisCuotasIncrementaVersionYEmiteEvento()
    {
        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.Mensual, 1800m);
        var entradas = Enumerable.Range(1, 6)
            .Select(mes => new EntradaDesembolsoProgramado(new DateOnly(2026, 6 + mes, 1), new Dinero(300m, "USD")))
            .ToArray();

        beca.ProgramarDesembolsos(new CodigoPeriodo("2026-2"), entradas, programaTieneMontoYModalidad: true, Ahora);

        Assert.Equal(1, beca.Version);
        Assert.Equal(6, beca.Desembolsos.Count);
        Assert.All(beca.Desembolsos, d =>
        {
            Assert.Equal(DestinatarioDesembolso.Becario, d.Destinatario);
            Assert.Equal(EstadoDesembolso.Programado, d.Estado);
            Assert.Equal(300m, d.Monto.Cantidad);
        });

        var evento = Assert.IsType<CalendarioDesembolsosProgramado>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(beca.Id, evento.BecaId);
        Assert.Equal("2026-2", evento.CodigoPeriodo);
        Assert.Equal(1800m, evento.TotalProgramado);
        Assert.Equal(6, evento.CantidadDesembolsos);
    }

    [Fact]
    public void ProgramarDesembolsos_DirectoUniversidad_AsignaUniversidadComoDestinatario()
    {
        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);

        beca.ProgramarDesembolsos(
            new CodigoPeriodo("2026-2"),
            [new EntradaDesembolsoProgramado(new DateOnly(2026, 9, 25), new Dinero(1200m, "USD"))],
            programaTieneMontoYModalidad: true,
            Ahora);

        var desembolso = Assert.Single(beca.Desembolsos);
        Assert.Equal(DestinatarioDesembolso.Universidad, desembolso.Destinatario);
        Assert.Equal(EstadoDesembolso.Programado, desembolso.Estado);
        Assert.Equal(1200m, desembolso.Monto.Cantidad);
    }

    [Fact]
    public void ProgramarDesembolsos_SuperaAprobadoEnCreacionOEdicion_RechazaConLiteralYConservaCalendarioYVersion()
    {
        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.PorPeriodo, 1200m);

        var exCreacion = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2026-2"),
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(1500m, "USD"))],
                programaTieneMontoYModalidad: true,
                Ahora));

        Assert.Equal("CALENDARIO_SUPERA_APROBADO", exCreacion.Codigo);
        Assert.Equal("El total programado para 2026-2 (1.500) supera lo aprobado en la oferta (1.200).", exCreacion.Message);
        Assert.Empty(beca.Desembolsos);
        Assert.Equal(0, beca.Version);

        beca.ProgramarDesembolsos(
            new CodigoPeriodo("2026-2"),
            [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(1200m, "USD"))],
            programaTieneMontoYModalidad: true,
            Ahora);

        var exEdicion = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2026-2"),
                [
                    new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(1200m, "USD")),
                    new EntradaDesembolsoProgramado(new DateOnly(2026, 11, 1), new Dinero(100m, "USD"))
                ],
                programaTieneMontoYModalidad: true,
                Ahora));

        Assert.Equal("CALENDARIO_SUPERA_APROBADO", exEdicion.Codigo);
        Assert.Equal(1, beca.Version);
        Assert.Equal(1200m, beca.Desembolsos.Sum(d => d.Monto.Cantidad));
    }

    [Fact]
    public void ProgramarDesembolsos_ConservaPagadoConIncidenciaYCanceladoSinContarCanceladosEnElTope()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pagado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 10), new Dinero(600m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Pagado);
        var cancelado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 15), new Dinero(400m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Cancelado);
        var conIncidencia = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 20), new Dinero(200m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.ConIncidencia);
        var programadoPrevio = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 10, 1), new Dinero(400m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);

        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.Mensual, 1200m, desembolsos: [pagado, cancelado, conIncidencia, programadoPrevio]);

        // Pagado (600) + ConIncidencia (200) = 800 no cancelados. Disponible para programar = 400 (el cancelado no consume tope).
        beca.ProgramarDesembolsos(
            periodo,
            [
                new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 15), new Dinero(200m, "USD")),
                new EntradaDesembolsoProgramado(new DateOnly(2026, 11, 15), new Dinero(200m, "USD"))
            ],
            programaTieneMontoYModalidad: true,
            Ahora);

        Assert.Contains(beca.Desembolsos, d => d.Id == pagado.Id && d.Estado == EstadoDesembolso.Pagado);
        Assert.Contains(beca.Desembolsos, d => d.Id == cancelado.Id && d.Estado == EstadoDesembolso.Cancelado);
        Assert.Contains(beca.Desembolsos, d => d.Id == conIncidencia.Id && d.Estado == EstadoDesembolso.ConIncidencia);
        Assert.DoesNotContain(beca.Desembolsos, d => d.Id == programadoPrevio.Id);
        Assert.Equal(2, beca.Desembolsos.Count(d => d.Estado == EstadoDesembolso.Programado));

        // Si el nuevo total + conservados (800) supera 1200, rechaza sin alterar.
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                periodo,
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 15), new Dinero(500m, "USD"))],
                programaTieneMontoYModalidad: true,
                Ahora));
        Assert.Equal("CALENDARIO_SUPERA_APROBADO", ex.Codigo);
    }

    /// <summary>
    /// Escenario «Edición con un pago pendiente de confirmar» (HU-19.1 Escenario 6, HU-20.1 Escenario 1,
    /// mostrar-desembolsos-pagos D8): el desembolso Programado con un pago Registrado se conserva y cuenta en el tope.
    /// </summary>
    [Fact]
    public void ProgramarDesembolsos_EdicionConUnPagoPendienteDeConfirmar_ConservaElDesembolsoYLoCuentaEnElTotal()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pagoRegistrado = new Pago(
            Guid.NewGuid(),
            new DateOnly(2026, 9, 10),
            new Dinero(600m, "USD"),
            "transferencia bancaria",
            DestinatarioDesembolso.Becario,
            Guid.NewGuid(),
            "Ana Pérez",
            Ahora);
        var conPagoPendiente = new Desembolso(
            Guid.NewGuid(),
            periodo,
            new DateOnly(2026, 9, 10),
            new Dinero(600m, "USD"),
            DestinatarioDesembolso.Becario,
            EstadoDesembolso.Programado,
            [pagoRegistrado]);
        var programado = new Desembolso(
            Guid.NewGuid(),
            periodo,
            new DateOnly(2026, 10, 10),
            new Dinero(600m, "USD"),
            DestinatarioDesembolso.Becario,
            EstadoDesembolso.Programado);

        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.Mensual, 1200m, desembolsos: [conPagoPendiente, programado]);

        beca.ProgramarDesembolsos(
            periodo,
            [
                new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 10), new Dinero(300m, "USD")),
                new EntradaDesembolsoProgramado(new DateOnly(2026, 11, 10), new Dinero(300m, "USD"))
            ],
            programaTieneMontoYModalidad: true,
            Ahora);

        var conservado = Assert.Single(beca.Desembolsos, d => d.Id == conPagoPendiente.Id);
        Assert.Equal(EstadoDesembolso.Programado, conservado.Estado);
        Assert.Contains(conservado.Pagos, p => p.Id == pagoRegistrado.Id && p.Estado == EstadoPago.Registrado);
        Assert.DoesNotContain(beca.Desembolsos, d => d.Id == programado.Id);
        Assert.Equal(3, beca.Desembolsos.Count);
        Assert.Equal(1200m, beca.Desembolsos.Sum(d => d.Monto.Cantidad));

        var evento = Assert.IsType<CalendarioDesembolsosProgramado>(Assert.Single(beca.EventosPendientes));
        Assert.Equal(1200m, evento.TotalProgramado);

        // El desembolso con el pago pendiente cuenta en el tope: 600 + 700 supera los 1.200 aprobados.
        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                periodo,
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 10), new Dinero(700m, "USD"))],
                programaTieneMontoYModalidad: true,
                Ahora));
        Assert.Equal("CALENDARIO_SUPERA_APROBADO", ex.Codigo);
    }

    [Theory]
    [InlineData(EstadoBeca.Otorgada, "BECA_NO_ACTIVA", "La beca de este becario aún no está Activa.")]
    [InlineData(EstadoBeca.Suspendida, "BECA_SUSPENDIDA", "La beca está suspendida. Sus desembolsos están en pausa.")]
    [InlineData(EstadoBeca.Revocada, "BECA_REVOCADA", "La beca está revocada. No recibe más desembolsos.")]
    [InlineData(EstadoBeca.Concluida, "BECA_CONCLUIDA", "La beca está concluida. No recibe más desembolsos.")]
    [InlineData(EstadoBeca.Inactiva, "BECA_INACTIVA", "La beca está inactiva y no recibe dinero en ese periodo.")]
    public void ProgramarDesembolsos_EstadoDistintoAActiva_RechazaConMensajeEsperado(
        EstadoBeca estado,
        string codigoEsperado,
        string mensajeEsperado)
    {
        var beca = CrearBeca(estado, ModalidadPago.Mensual, 1200m);

        var ex = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2026-2"),
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(300m, "USD"))],
                programaTieneMontoYModalidad: true,
                Ahora));

        Assert.Equal(codigoEsperado, ex.Codigo);
        Assert.Equal(mensajeEsperado, ex.Message);
    }

    [Fact]
    public void ProgramarDesembolsos_ValidacionesDeProgramaTramoMonedaYEntradas()
    {
        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.Mensual, 1200m);

        var exPrograma = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2026-2"),
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(300m, "USD"))],
                programaTieneMontoYModalidad: false,
                Ahora));
        Assert.Equal("PROGRAMA_SIN_MONTO_NI_MODALIDAD", exPrograma.Codigo);
        Assert.Equal(MensajesBeca.ProgramaSinMontoNiModalidad, exPrograma.Message);

        var exTramo = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2027-1"),
                [new EntradaDesembolsoProgramado(new DateOnly(2027, 2, 1), new Dinero(300m, "USD"))],
                programaTieneMontoYModalidad: true,
                Ahora));
        Assert.Equal("TRAMO_PERIODO_NO_ENCONTRADO", exTramo.Codigo);

        var exVacios = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(new CodigoPeriodo("2026-2"), [], programaTieneMontoYModalidad: true, Ahora));
        Assert.Equal("DESEMBOLSOS_VACIOS", exVacios.Codigo);

        var exMoneda = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2026-2"),
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(300m, "EUR"))],
                programaTieneMontoYModalidad: true,
                Ahora));
        Assert.Equal("MONEDA_DESEMBOLSO_INCOMPATIBLE", exMoneda.Codigo);

        var exMontoCero = Assert.Throws<ExcepcionDeDominio>(() =>
            beca.ProgramarDesembolsos(
                new CodigoPeriodo("2026-2"),
                [new EntradaDesembolsoProgramado(new DateOnly(2026, 10, 1), new Dinero(0m, "USD"))],
                programaTieneMontoYModalidad: true,
                Ahora));
        Assert.Equal("DESEMBOLSO_MONTO_INVALIDO", exMontoCero.Codigo);
    }

    [Fact]
    public void SuspenderYReanudar_AplazaDesembolsosEnRangoYLosDevuelveAProgramado()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pasado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 10), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);
        var enRango = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 10, 5), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);
        var posterior = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 12, 1), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);

        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.Mensual, 1800m, desembolsos: [pasado, enRango, posterior]);

        beca.Suspender("Falta constancia", "Entregar constancia", new DateOnly(2026, 11, 15), indefinida: false, Ahora);

        Assert.Equal(EstadoDesembolso.Programado, pasado.Estado);
        Assert.Equal(EstadoDesembolso.Aplazado, enRango.Estado);
        Assert.Equal(EstadoDesembolso.Programado, posterior.Estado);

        beca.Reanudar("Constancia validada", Ahora.AddDays(10));

        Assert.Equal(EstadoDesembolso.Programado, enRango.Estado);
    }

    [Fact]
    public void SuspenderIndefinidaYRevocar_AplazaFuturosYCancelaPendientesSinTocarPagados()
    {
        var periodo = new CodigoPeriodo("2026-2");
        var pagado = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 9, 10), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Pagado);
        var futuro1 = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 10, 1), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.Programado);
        var futuro2 = new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 11, 1), new Dinero(300m, "USD"), DestinatarioDesembolso.Becario, EstadoDesembolso.ConIncidencia);

        var beca = CrearBeca(EstadoBeca.Activa, ModalidadPago.Mensual, 1800m, desembolsos: [pagado, futuro1, futuro2]);

        beca.Suspender("Revisión indefinida", "Presentarse en coordinación", fechaRevision: null, indefinida: true, Ahora);
        Assert.Equal(EstadoDesembolso.Aplazado, futuro1.Estado);
        Assert.Equal(EstadoDesembolso.ConIncidencia, futuro2.Estado);
        Assert.Equal(EstadoDesembolso.Pagado, pagado.Estado);

        beca.Revocar("Incumplimiento confirmado", incumplimientoGrave: false, Ahora.AddDays(5));
        Assert.Equal(EstadoDesembolso.Cancelado, futuro1.Estado);
        Assert.Equal(EstadoDesembolso.Cancelado, futuro2.Estado);
        Assert.Equal(EstadoDesembolso.Pagado, pagado.Estado);
    }
}
