using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

public interface IVigenciaComite
{
    Task<bool> PrepararIntentoAsync(RegistroEnvio envio, CancellationToken ct);
}