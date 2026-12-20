using System.Threading.Channels;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;

/// <summary>
/// Cola en memoria (Channel) que separa la solicitud HTTP de exportación de auditoría de su generación en segundo plano
/// (RF-36, HU-36.1 Esc. 9 / FA-5). Las exportaciones en PREPARANDO se reencolan al arrancar.
/// </summary>
public sealed class ColaExportacionesAuditoriaChannel : IColaExportacionesAuditoria
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ChannelReader<Guid> Reader => _channel.Reader;

    public ValueTask EncolarAsync(Guid exportacionId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(exportacionId, ct);
}
