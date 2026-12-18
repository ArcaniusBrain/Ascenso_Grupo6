using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Xunit;

namespace Ascenso.BuildingBlocks.Tests;

/// <summary>
/// Compatibilidad v1 de los contratos que alimentan el reporte institucional de S6 (RF-34, HU-34.1):
/// un mensaje publicado antes de agregar las propiedades opcionales se lee con <c>null</c>,
/// y uno nuevo conserva sus valores.
/// </summary>
public sealed class ContratosReporteInstitucionalTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void BecaActivadaV1_SinPostulacionId_SeLeeConNull_YConPostulacionId_LaConserva()
    {
        const string antiguo = """{"becaId":"6f0c7a43-4b0c-4b0a-9d0a-1f6c0b7d2a11","postulanteId":"0b1d2a33-1c2d-4e5f-8a9b-0c1d2e3f4a5b","programaId":"9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d","codigoPeriodo":"2026-2"}""";
        var leido = JsonSerializer.Deserialize<BecaActivadaV1>(antiguo, Web)!;
        Assert.Null(leido.PostulacionId);
        Assert.Null(leido.UniversidadId);

        var postulacionId = Guid.NewGuid();
        var nuevo = new BecaActivadaV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", Guid.NewGuid(), postulacionId);
        var ida = JsonSerializer.Deserialize<BecaActivadaV1>(JsonSerializer.Serialize(nuevo, Web), Web)!;
        Assert.Equal(postulacionId, ida.PostulacionId);
    }

    [Fact]
    public void EventosDeBecaYPago_SinCodigoPeriodo_SeLeenConNull_YConCodigoPeriodo_LoConservan()
    {
        var becaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();
        var desembolsoId = Guid.NewGuid();

        Assert.Null(JsonSerializer.Deserialize<BecaSuspendidaV1>(
            $$"""{"becaId":"{{becaId}}","postulanteId":"{{Guid.NewGuid()}}","programaId":"{{Guid.NewGuid()}}","tipoSuspension":"Suspension","fechaRevision":null}""", Web)!.CodigoPeriodo);
        Assert.Null(JsonSerializer.Deserialize<BecaRevocadaV1>(
            $$"""{"becaId":"{{becaId}}","postulanteId":"{{Guid.NewGuid()}}","programaId":"{{Guid.NewGuid()}}","montoNoDesembolsado":100,"moneda":"USD"}""", Web)!.CodigoPeriodo);
        Assert.Null(JsonSerializer.Deserialize<BecaInactivadaV1>(
            $$"""{"becaId":"{{becaId}}","postulanteId":"{{Guid.NewGuid()}}","programaId":"{{Guid.NewGuid()}}","motivo":"NO_RENOVADA"}""", Web)!.CodigoPeriodo);
        Assert.Null(JsonSerializer.Deserialize<PagoConfirmadoV1>(
            $$"""{"becaId":"{{becaId}}","programaId":"{{Guid.NewGuid()}}","desembolsoId":"{{desembolsoId}}","pagoId":"{{pagoId}}","monto":500,"moneda":"USD","destinatario":"Ana","fechaPago":"2026-10-01"}""", Web)!.CodigoPeriodo);
        Assert.Null(JsonSerializer.Deserialize<PagoFallidoV1>(
            $$"""{"becaId":"{{becaId}}","desembolsoId":"{{desembolsoId}}","pagoId":"{{pagoId}}","motivo":"Marcado como fallido"}""", Web)!.CodigoPeriodo);
        Assert.Null(JsonSerializer.Deserialize<PagoDevueltoV1>(
            $$"""{"becaId":"{{becaId}}","desembolsoId":"{{desembolsoId}}","pagoId":"{{pagoId}}","motivo":"Marcado como devuelto"}""", Web)!.CodigoPeriodo);

        var pago = new PagoConfirmadoV1(becaId, Guid.NewGuid(), desembolsoId, pagoId, 500m, "USD", "Ana", new DateOnly(2026, 10, 1), "2026-2");
        Assert.Equal("2026-2", JsonSerializer.Deserialize<PagoConfirmadoV1>(JsonSerializer.Serialize(pago, Web), Web)!.CodigoPeriodo);

        var inactivada = new BecaInactivadaV1(becaId, Guid.NewGuid(), Guid.NewGuid(), "NO_RENOVADA", "2026-2");
        Assert.Equal("2026-2", JsonSerializer.Deserialize<BecaInactivadaV1>(JsonSerializer.Serialize(inactivada, Web), Web)!.CodigoPeriodo);
    }

    [Fact]
    public void PostulacionRecibidaV1_NoTransportaCedulaNiDatosSocioeconomicos()
    {
        var nombres = typeof(PostulacionRecibidaV1).GetProperties().Select(p => p.Name).ToArray();

        Assert.Contains("UniversidadId", nombres);
        Assert.Contains("Carrera", nombres);
        Assert.DoesNotContain("Cedula", nombres);
        Assert.DoesNotContain("IngresoFamiliar", nombres);
        Assert.DoesNotContain("ComposicionFamiliar", nombres);
    }

    [Fact]
    public void PeriodoAbiertoV1_SerializaYDeserializa()
    {
        var evento = new PeriodoAbiertoV1(Guid.NewGuid(), "2026-1", DateTimeOffset.Parse("2026-01-10T12:00:00Z"));

        var ida = JsonSerializer.Deserialize<PeriodoAbiertoV1>(JsonSerializer.Serialize(evento, Web), Web);

        Assert.Equal(evento, ida);
    }
}
