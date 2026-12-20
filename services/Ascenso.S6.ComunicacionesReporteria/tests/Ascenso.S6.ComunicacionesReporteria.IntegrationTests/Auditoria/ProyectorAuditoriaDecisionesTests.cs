using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Auditoria;

public sealed class ProyectorAuditoriaDecisionesTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 10, 1, 14, 0, 0, TimeSpan.Zero);

    private static DecisionRegistradaV1 CrearDecision(
        Guid id,
        string tipoDecision,
        string tipoSujeto,
        Guid? programaId,
        DateTimeOffset ocurridoEnUtc,
        string justificacion,
        string? datosResumenJson = null) =>
        new(
            id,
            tipoDecision,
            tipoSujeto,
            Guid.NewGuid().ToString("D"),
            programaId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "FINANZAS",
            false,
            ocurridoEnUtc,
            justificacion,
            "Registrado",
            "Confirmado",
            "S4",
            datosResumenJson);

    [Fact]
    public async Task Proyector_AceptaDecisionRegistradaV1_Y_PuntoV1_ConInboxIdempotente()
    {
        var aud = new AuditoriaEnMemoria(new EstadoFinancieroEnMemoria());
        var proyector = new ProyectorAuditoriaDecisiones(aud, new RelojSistemaCaracas());
        var programaId = Guid.NewGuid();

        var id1 = Guid.NewGuid();
        var sobre = new IntegrationEventEnvelope<DecisionRegistradaV1>(
            id1, "DecisionRegistradaV1", 1, Guid.NewGuid(), T0, "S4", Guid.NewGuid(), id1,
            CrearDecision(id1, "SUSPENSION", "BECA", programaId, T0, "Falta constancia"));
        var json1 = JsonSerializer.Serialize(sobre, Web);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await proyector.ProcesarEventoAsync(id1, "DecisionRegistradaV1", json1));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await proyector.ProcesarEventoAsync(id1, "DecisionRegistradaV1", json1));

        var id2 = Guid.NewGuid();
        var json2 = JsonSerializer.Serialize(CrearDecision(id2, "POSTULACION_RECIBIDA", "POSTULACION", programaId, T0.AddMinutes(5), "Recibida"), Web);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await proyector.ProcesarEventoAsync(id2, "DecisionRegistrada.v1", json2));

        Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, await proyector.ProcesarEventoAsync(Guid.NewGuid(), "OtroEvento.v1", "{}"));

        var decisiones = await aud.ConsultarDecisionesAsync(programaId);
        Assert.Equal(2, decisiones.Count);
        Assert.Equal(id1, decisiones[0].RegistroDecisionId);
        Assert.Equal(id2, decisiones[1].RegistroDecisionId);
    }

    [Fact]
    public async Task Proyector_ExtraeSoloPagoIdYMetodo_Y_NoSobrescribeRegistroExistente()
    {
        var aud = new AuditoriaEnMemoria(new EstadoFinancieroEnMemoria());
        var proyector = new ProyectorAuditoriaDecisiones(aud, new RelojSistemaCaracas());
        var programaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();
        var decReg = Guid.NewGuid();
        var decConf = Guid.NewGuid();

        var datosReg = JsonSerializer.Serialize(new
        {
            pagoId,
            metodo = "Transferencia",
            campoExtraNoAlmacenado = "dato-sensible-que-no-debe-guardarse"
        }, Web);
        var datosConf = JsonSerializer.Serialize(new
        {
            pagoId,
            metodo = "Pago Móvil"
        }, Web);

        await proyector.ProcesarEventoAsync(
            decReg,
            "DecisionRegistradaV1",
            JsonSerializer.Serialize(CrearDecision(decReg, "PAGO_REGISTRADO", "BECA", programaId, T0, "Registro inicial", datosReg), Web));

        // Segundo evento con el mismo RegistroDecisionId y distinta justificación: append-only no sobrescribe.
        await proyector.ProcesarEventoAsync(
            Guid.NewGuid(),
            "DecisionRegistradaV1",
            JsonSerializer.Serialize(CrearDecision(decReg, "PAGO_REGISTRADO", "BECA", programaId, T0, "Intento de alteración", datosReg), Web));

        var doc = Assert.Single(aud.ObtenerDocumentosCrudos());
        Assert.Equal("Registro inicial", doc.Justificacion);
        Assert.Equal(pagoId.ToString("D"), doc.PagoIdExtraido);
        Assert.Equal("Transferencia", doc.MetodoPagoExtraido);

        // Cuando llega PAGO_CONFIRMADO con método para el mismo pagoId, prevalece al correlacionar.
        await proyector.ProcesarEventoAsync(
            decConf,
            "DecisionRegistradaV1",
            JsonSerializer.Serialize(CrearDecision(decConf, "PAGO_CONFIRMADO", "BECA", programaId, T0.AddMinutes(2), "Confirmado", datosConf), Web));

        var metodos = await aud.ObtenerMetodosPorPagoAsync([pagoId]);
        Assert.Equal("Pago Móvil", metodos[pagoId]);
    }
}
