using System.Threading.Channels;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;

/// <summary>
/// Cola en memoria (Channel) que separa la solicitud HTTP de exportación de la generación del archivo
/// del estado financiero (RF-23, HU-23.1 Esc. 8 / FA-3). Las exportaciones en PREPARANDO se reencolan al arrancar.
/// </summary>
public sealed class ColaExportacionesFinancierasChannel : IColaExportacionesFinancieras
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ChannelReader<Guid> Reader => _channel.Reader;

    public ValueTask EncolarAsync(Guid exportacionId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(exportacionId, ct);
}
