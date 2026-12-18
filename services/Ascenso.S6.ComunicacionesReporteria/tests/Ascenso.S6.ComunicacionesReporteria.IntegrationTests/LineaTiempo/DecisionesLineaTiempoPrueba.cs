using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LineaTiempo;

/// <summary>
/// Fabrica mensajes DecisionRegistradaV1 iguales a los que publican S4 y S5
/// (UnidadAtomicaDecisiones.CrearOutboxParaDecision), para alimentar el proyector en las pruebas.
/// </summary>
internal static class DecisionesLineaTiempoPrueba
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public sealed record Mensaje(Guid EventId, string EventType, string PayloadJson, Guid RegistroDecisionId);

    public static Mensaje Otorgamiento(Guid becaId, Guid programaId, Guid titular, DateTimeOffset ocurrido, string periodo = "2026-2") =>
        Crear(RegistroDecision.Crear(
            TipoDecision.OFERTA_ACEPTADA,
            SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, Guid.NewGuid()),
            ActorDecision.Usuario(titular, "POSTULANTE"),
            ocurrido,
            "Aceptación formal de la oferta de beca por el postulante titular.",
            "S4",
            Guid.NewGuid(),
            programaId: programaId,
            propietarioUsuarioId: titular,
            estadoAnterior: "Pendiente",
            estadoNuevo: "Aceptada",
            datosJson: JsonSerializer.Serialize(new { ofertaId = Guid.NewGuid(), becaId, periodo, exigeCompromiso = false }, JsonOptions)));

    public static Mensaje DeBeca(
        TipoDecision tipo,
        Guid becaId,
        Guid? programaId,
        Guid? titular,
        DateTimeOffset ocurrido,
        object? datos = null,
        string justificacion = "Justificación del coordinador",
        string? estadoNuevo = null,
        string servicio = "S4") =>
        Crear(RegistroDecision.Crear(
            tipo,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, becaId),
            ActorDecision.Usuario(Guid.NewGuid(), "COORDINADOR"),
            ocurrido,
            justificacion,
            servicio,
            Guid.NewGuid(),
            programaId: programaId,
            propietarioUsuarioId: titular,
            estadoNuevo: estadoNuevo,
            datosJson: datos is null ? null : JsonSerializer.Serialize(datos, JsonOptions)));

    public static Mensaje Crear(RegistroDecision registro)
    {
        var outbox = UnidadAtomicaDecisiones.CrearOutboxParaDecision(registro);
        return new Mensaje(outbox.Id, outbox.EventType, outbox.PayloadJson, registro.Id);
    }

    public static Task<ResultadoConsumoEvento> ProcesarAsync(this ProyectorLineaTiempoBeca proyector, Mensaje mensaje) =>
        proyector.ProcesarEventoAsync(mensaje.EventId, mensaje.EventType, mensaje.PayloadJson);

    public sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(ahora);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
