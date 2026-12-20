using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Xunit;

namespace Ascenso.BuildingBlocks.Tests;

/// <summary>Forma v1 de los contratos de la recepción de reportes por API (RF-24, HU-24.3).</summary>
public sealed class ContratosReportesPorApiTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ConvenioYLote_ConservanSusDatosAlSerializar()
    {
        var convenio = new ConvenioUniversidadActualizadoV1(Guid.NewGuid(), "Universidad del Norte", "API", DateTimeOffset.UnixEpoch);
        var lote = new LoteAcademicoRecibidoV1(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        Assert.Equal(convenio, JsonSerializer.Deserialize<ConvenioUniversidadActualizadoV1>(JsonSerializer.Serialize(convenio, Web), Web));
        Assert.Equal(lote, JsonSerializer.Deserialize<LoteAcademicoRecibidoV1>(JsonSerializer.Serialize(lote, Web), Web));
    }

    [Fact]
    public void LoteRecibido_NoLlevaDatosAcademicos()
    {
        var propiedades = typeof(LoteAcademicoRecibidoV1).GetProperties().Select(p => p.Name).Order();

        Assert.Equal(["LoteId", "RecibidoUtc", "UniversidadId"], propiedades);
    }
}
