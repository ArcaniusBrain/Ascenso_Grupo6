using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Puerto de solo lectura para consultar los beneficios vigentes y ofertas pendientes de una persona
/// en la frontera privada S3 -> S4 (<c>GET /internal/v1/beneficios-persona/{personaId}/vigentes</c>, HU-01.2, C2, S6).
/// </summary>
public interface IConsultaBeneficiosVigentesPersona
{
    Task<IReadOnlyList<BeneficioVigenteInternoDto>> ListarVigentesAsync(
        Guid personaId,
        string? codigoPeriodo,
        CancellationToken ct = default);
}
