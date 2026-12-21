using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.SharedKernel.Tiempo;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;

/// <summary>
/// Pruebas del proyector de estado financiero (los 15 eventos, Inbox idempotente y llegada fuera de orden).
/// </summary>
public sealed class ProyectorEstadoFinancieroTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly EstadoFinancieroEnMemoria _almacen = new();
    private readonly ProyectorEstadoFinanciero _proyector;

    public ProyectorEstadoFinancieroTests()
    {
        _proyector = new ProyectorEstadoFinanciero(_almacen, new RelojSistemaCaracas());
    }

    [Fact]
    public async Task Proyector_IgnoraEventosNoRelevantesYOmiteDuplicadosInbox()
    {
        var noRel = await _proyector.ProcesarEventoAsync(Guid.NewGuid(), "UsuarioRegistrado.v1", "{}", T0);
        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, noRel);

        var eventId = Guid.NewGuid();
        var json = Json(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Donante", Guid.NewGuid(), "2026-2", 5_000m, "USD", T0));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await _proyector.ProcesarEventoAsync(eventId, "AporteRegistrado.v1", json, T0));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await _proyector.ProcesarEventoAsync(eventId, "AporteRegistrado.v1", json, T0));
    }

    [Fact]
    public async Task Proyector_ProcesaLos15EventosYCalculaSaldosConsistentes()
    {
        var programaId = Guid.NewGuid();
        var beca1 = Guid.NewGuid();
        var beca2 = Guid.NewGuid();
        var ofertaAceptada = Guid.NewGuid();
        var ofertaPendiente = Guid.NewGuid();
        var ofertaRechazada = Guid.NewGuid();
        var ofertaExpirada = Guid.NewGuid();
        var renPendiente = Guid.NewGuid();
        var renAprobada = Guid.NewGuid();
        var renRechazada = Guid.NewGuid();
        var pagoOk = Guid.NewGuid();
        var pagoFallido = Guid.NewGuid();
        var pagoDevuelto = Guid.NewGuid();

        await Enviar("AporteRegistrado.v1", new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Donante", programaId, "2026-2", 50_000m, "USD", T0));
        await Enviar("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaAceptada, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 10_000m, 2, "USD", new DateOnly(2026, 9, 30)));
        await Enviar("OfertaAceptada.v1", new OfertaAceptadaV1(ofertaAceptada, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 10_000m, "USD"));
        await Enviar("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaPendiente, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 2_000m, 1, "USD", new DateOnly(2026, 9, 30)));
        await Enviar("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaRechazada, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 1_500m, 1, "USD", new DateOnly(2026, 9, 30)));
        await Enviar("OfertaRechazada.v1", new OfertaRechazadaV1(ofertaRechazada, Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), 1_500m, "USD"));
        await Enviar("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaExpirada, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 1_000m, 1, "USD", new DateOnly(2026, 9, 30)));
        await Enviar("OfertaExpirada.v1", new OfertaExpiradaV1(ofertaExpirada, Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), 1_000m, "USD"));

        await Enviar("BecaActivada.v1", new BecaActivadaV1(beca1, Guid.NewGuid(), programaId, "2026-2"), T0);
        await Enviar("BecaSuspendida.v1", new BecaSuspendidaV1(beca1, Guid.NewGuid(), programaId, "TEMPORAL", null), T0.AddMinutes(1));
        await Enviar("BecaInactivada.v1", new BecaInactivadaV1(beca1, Guid.NewGuid(), programaId, "NO_RENOVADA"), T0.AddMinutes(2));
        await Enviar("BecaRevocada.v1", new BecaRevocadaV1(beca2, Guid.NewGuid(), programaId, 1_000m, "USD"), T0.AddMinutes(3));

        await Enviar("RenovacionSolicitada.v1", new RenovacionSolicitadaV1(renPendiente, beca1, Guid.NewGuid(), programaId, "2027-1", Guid.NewGuid(), true, 3_000m, "USD"));
        await Enviar("RenovacionSolicitada.v1", new RenovacionSolicitadaV1(renAprobada, beca1, Guid.NewGuid(), programaId, "2027-2", Guid.NewGuid(), true, 2_000m, "USD"));
        await Enviar("RenovacionAprobada.v1", new RenovacionAprobadaV1(renAprobada, beca1, Guid.NewGuid(), programaId, "2027-2", Guid.NewGuid(), true, 2_000m, "USD"));
        await Enviar("RenovacionSolicitada.v1", new RenovacionSolicitadaV1(renRechazada, beca1, Guid.NewGuid(), programaId, "2027-3", Guid.NewGuid(), true, 4_000m, "USD"));
        await Enviar("RenovacionRechazada.v1", new RenovacionRechazadaV1(renRechazada, beca1, Guid.NewGuid(), programaId, "2027-3", Guid.NewGuid(), true, 4_000m, "USD"));

        await Enviar("PagoConfirmado.v1", new PagoConfirmadoV1(beca1, programaId, Guid.NewGuid(), pagoOk, 4_000m, "USD", "BECARIO", new DateOnly(2026, 9, 10)));
        await Enviar("PagoConfirmado.v1", new PagoConfirmadoV1(beca1, programaId, Guid.NewGuid(), pagoFallido, 500m, "USD", "BECARIO", new DateOnly(2026, 9, 11)));
        await Enviar("PagoFallido.v1", new PagoFallidoV1(beca1, Guid.NewGuid(), pagoFallido, "Error banco"));
        await Enviar("PagoConfirmado.v1", new PagoConfirmadoV1(beca1, programaId, Guid.NewGuid(), pagoDevuelto, 300m, "USD", "BECARIO", new DateOnly(2026, 9, 12)));
        await Enviar("PagoDevuelto.v1", new PagoDevueltoV1(beca1, Guid.NewGuid(), pagoDevuelto, "Cuenta cerrada"));

        var datos = await _almacen.CargarHechosProgramaAsync(programaId);
        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(50_000m, r.PresupuestoTotal);
        Assert.Equal(4_000m, r.Desembolsado);
        // OtorgadoBruto = 10_000 + 2_000 = 12_000; revocado = 1_000 -> neto = 11_000; menos 4_000 desembolsados = 7_000 comprometido becas
        Assert.Equal(7_000m, r.ComprometidoBecas);
        Assert.Equal(2_000m, r.ComprometidoOfertasPendientes);
        Assert.Equal(3_000m, r.ComprometidoRenovacionesPendientes);
        Assert.Equal(12_000m, r.Comprometido);
        Assert.Equal(34_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.Inactivas);
        Assert.Equal(1, r.DesgloseBecas.Revocadas);
    }

    [Fact]
    public async Task Proyector_ToleraLlegadaFueraDeOrden_EnOfertasRenovacionesPagosYBecas()
    {
        var programaId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var renId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();

        // OfertaRechazada llega antes que OfertaEmitida -> no debe revertir a PENDIENTE.
        await Enviar("OfertaRechazada.v1", new OfertaRechazadaV1(ofertaId, Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), 2_000m, "USD"));
        await Enviar("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 2_000m, 1, "USD", new DateOnly(2026, 9, 30)));

        // RenovacionAprobada llega antes que RenovacionSolicitada -> debe mantenerse APROBADA.
        await Enviar("RenovacionAprobada.v1", new RenovacionAprobadaV1(renId, becaId, Guid.NewGuid(), programaId, "2027-2", Guid.NewGuid(), true, 3_000m, "USD"));
        await Enviar("RenovacionSolicitada.v1", new RenovacionSolicitadaV1(renId, becaId, Guid.NewGuid(), programaId, "2027-2", Guid.NewGuid(), true, 3_000m, "USD"));

        // BecaRevocada llega antes que BecaActivada -> Revocada es terminal.
        await Enviar("BecaRevocada.v1", new BecaRevocadaV1(becaId, Guid.NewGuid(), programaId, 500m, "USD"));
        await Enviar("BecaActivada.v1", new BecaActivadaV1(becaId, Guid.NewGuid(), programaId, "2026-2"), T0.AddDays(5));

        // PagoFallido llega antes que PagoConfirmado -> incidencia se preserva y no cuenta como desembolsado.
        await Enviar("PagoFallido.v1", new PagoFallidoV1(becaId, Guid.NewGuid(), pagoId, "Rechazado"));
        await Enviar("PagoConfirmado.v1", new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoId, 800m, "USD", "BECARIO", new DateOnly(2026, 9, 5)));

        var datos = await _almacen.CargarHechosProgramaAsync(programaId);
        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal(0m, r.ComprometidoOfertasPendientes);
        Assert.Equal(0m, r.ComprometidoRenovacionesPendientes);
        Assert.Equal(0m, r.Desembolsado);
        Assert.Equal(2_500m, r.ComprometidoBecas); // 3_000 aprobada - 500 revocado
        Assert.Equal(1, r.DesgloseBecas.Revocadas);
        Assert.Equal(0, r.DesgloseBecas.Activas);
    }

    [Fact]
    public async Task Proyector_EventosDeS4DentroDelSobre_ProyectanSusValoresYLasCifrasDelPrograma()
    {
        var programaId = Guid.NewGuid();
        var becaActiva = Guid.NewGuid();
        var becaRevocada = Guid.NewGuid();
        var ofertaAceptada = Guid.NewGuid();
        var ofertaPendiente = Guid.NewGuid();
        var renovacion = Guid.NewGuid();
        var pagoOk = Guid.NewGuid();
        var desembolsoOk = Guid.NewGuid();
        var pagoFallido = Guid.NewGuid();

        // S2 publica el evento solo; S4 lo publica dentro del sobre IntegrationEventEnvelope.
        await Enviar("AporteRegistrado.v1", new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Donante", programaId, "2026-2", 50_000m, "USD", T0));
        await EnviarEnSobre("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaAceptada, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 10_000m, 2, "USD", new DateOnly(2026, 9, 30)));
        await EnviarEnSobre("OfertaAceptada.v1", new OfertaAceptadaV1(ofertaAceptada, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 10_000m, "USD"));
        await EnviarEnSobre("OfertaEmitida.v1", new OfertaEmitidaV1(ofertaPendiente, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 2_000m, 1, "USD", new DateOnly(2026, 9, 30)));
        await EnviarEnSobre("BecaActivada.v1", new BecaActivadaV1(becaActiva, Guid.NewGuid(), programaId, "2026-2"));
        await EnviarEnSobre("BecaRevocada.v1", new BecaRevocadaV1(becaRevocada, Guid.NewGuid(), programaId, 1_000m, "USD"), T0.AddMinutes(1));
        await EnviarEnSobre("RenovacionSolicitada.v1", new RenovacionSolicitadaV1(renovacion, becaActiva, Guid.NewGuid(), programaId, "2027-1", Guid.NewGuid(), true, 3_000m, "USD"));
        await EnviarEnSobre("PagoConfirmado.v1", new PagoConfirmadoV1(becaActiva, programaId, desembolsoOk, pagoOk, 4_000m, "USD", "BECARIO", new DateOnly(2026, 9, 10), "2026-2"));
        await EnviarEnSobre("PagoConfirmado.v1", new PagoConfirmadoV1(becaActiva, programaId, Guid.NewGuid(), pagoFallido, 500m, "USD", "BECARIO", new DateOnly(2026, 9, 11)));
        await EnviarEnSobre("PagoFallido.v1", new PagoFallidoV1(becaActiva, Guid.NewGuid(), pagoFallido, "Error banco"));

        var datos = await _almacen.CargarHechosProgramaAsync(programaId);

        Assert.Equal(new HashSet<Guid> { ofertaAceptada, ofertaPendiente }, datos.Ofertas.Select(o => o.OfertaId).ToHashSet());
        Assert.All(datos.Ofertas, o => Assert.Equal("USD", o.Moneda));
        Assert.Equal(new HashSet<Guid> { becaActiva, becaRevocada }, datos.Becas.Select(b => b.BecaId).ToHashSet());
        var renovacionProyectada = Assert.Single(datos.Renovaciones);
        Assert.Equal((renovacion, becaActiva, "2027-1", 3_000m, "USD"),
            (renovacionProyectada.SolicitudRenovacionId, renovacionProyectada.BecaId, renovacionProyectada.CodigoPeriodo, renovacionProyectada.Monto, renovacionProyectada.Moneda));
        var pago = Assert.Single(datos.Pagos, p => p.PagoId == pagoOk);
        Assert.Equal((becaActiva, (Guid?)programaId, 4_000m, "USD", (Guid?)desembolsoOk, "BECARIO", "2026-2"),
            (pago.BecaId, pago.ProgramaId, pago.Monto, pago.Moneda, pago.DesembolsoId, pago.Destinatario, pago.CodigoPeriodo));
        Assert.Equal("FALLIDO", Assert.Single(datos.Pagos, p => p.PagoId == pagoFallido).Incidencia);

        var r = CalculadoraEstadoFinanciero.Calcular(datos);

        Assert.Equal("USD", r.Moneda);
        Assert.Equal(50_000m, r.PresupuestoTotal);
        Assert.Equal(4_000m, r.Desembolsado);
        // Otorgado 10_000 - revocado 1_000 - desembolsado 4_000 = 5_000 en becas; más 2_000 de oferta y 3_000 de renovación pendientes.
        Assert.Equal(5_000m, r.ComprometidoBecas);
        Assert.Equal(2_000m, r.ComprometidoOfertasPendientes);
        Assert.Equal(3_000m, r.ComprometidoRenovacionesPendientes);
        Assert.Equal(10_000m, r.Comprometido);
        Assert.Equal(36_000m, r.Disponible);
        Assert.Equal(1, r.DesgloseBecas.Activas);
        Assert.Equal(1, r.DesgloseBecas.Revocadas);
        Assert.False(r.SinMovimientos);
    }

    private Task<ResultadoConsumoEvento> EnviarEnSobre<T>(string tipo, T payload, DateTimeOffset? instante = null)
        where T : notnull
    {
        var eventId = Guid.NewGuid();
        var json = SobreEventoPrueba.Serializar(eventId, tipo, payload, instante ?? T0);
        return _proyector.ProcesarEventoAsync(eventId, tipo, json, instante ?? T0);
    }

    private Task<ResultadoConsumoEvento> Enviar<T>(string tipo, T payload, DateTimeOffset? instante = null) =>
        _proyector.ProcesarEventoAsync(Guid.NewGuid(), tipo, Json(payload), instante ?? T0);

    private static string Json<T>(T valor) => JsonSerializer.Serialize(valor, Web);
}
