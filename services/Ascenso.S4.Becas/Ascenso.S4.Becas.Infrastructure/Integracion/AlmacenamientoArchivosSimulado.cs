using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Infrastructure.Integracion;

/// <summary>
/// Implementación simulada del ACL de almacenamiento documental privado (<see cref="IAlmacenamientoArchivos"/>, ADR-06).
/// Reemplazar en integración final por el adaptador oficial hacia Firebase Storage de la Fundación Ascenso.
/// </summary>
public sealed class AlmacenamientoArchivosSimulado : IAlmacenamientoArchivos
{
    public Task<ReferenciaArchivo> GuardarCartaOfertaAsync(SolicitudCartaOferta solicitud, CancellationToken ct = default)
    {
        var rutaInterna = $"ofertas/{solicitud.ProgramaId:D}/{solicitud.OfertaId:D}/carta-otorgamiento.pdf";
        return Task.FromResult(new ReferenciaArchivo(rutaInterna));
    }
}
