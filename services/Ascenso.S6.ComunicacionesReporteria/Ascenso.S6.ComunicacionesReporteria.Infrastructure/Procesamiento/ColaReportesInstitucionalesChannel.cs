using System.Threading.Channels;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;

/// <summary>
/// Cola en memoria (Channel) que separa la solicitud HTTP del cálculo del consolidado institucional
/// (HU-34.1 E3, E10). Las solicitudes que quedan en PREPARANDO se vuelven a encolar al arrancar.
/// </summary>
public sealed class ColaReportesInstitucionalesChannel : IColaReportesInstitucionales
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ChannelReader<Guid> Reader => _channel.Reader;

    public ValueTask EncolarAsync(Guid solicitudId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(solicitudId, ct);
}
