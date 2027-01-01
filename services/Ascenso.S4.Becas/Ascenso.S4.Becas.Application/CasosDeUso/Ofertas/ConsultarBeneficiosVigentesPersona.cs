using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>
/// Beneficio vigente o en curso devuelto por la frontera privada S3 -> S4
/// (<c>GET /internal/v1/beneficios-persona/{personaId}/vigentes</c>, HU-01.2, C2, C3, R39).
/// </summary>
public sealed record BeneficioVigenteInternoDto(
    Guid? BecaId,
    Guid? OfertaId,
    Guid? ProgramaId,
    string CodigoPeriodo,
    string Alcance,
    decimal MontoPeriodo,
    string Moneda,
    string Estado);

public sealed record BeneficiosVigentesPersonaDto(
    bool TieneBecaActiva,
    DateTimeOffset ConsultadoEnUtc,
    IReadOnlyList<BeneficioVigenteInternoDto> Beneficios);

public sealed record ConsultarBeneficiosVigentesPersonaQuery(
    Guid PersonaId,
    string? CodigoPeriodo = null) : IRequest<BeneficiosVigentesPersonaDto>;

public sealed class ConsultarBeneficiosVigentesPersonaHandler(
    IConsultaBeneficiosVigentesPersona consulta,
    IRelojNegocio reloj)
    : IRequestHandler<ConsultarBeneficiosVigentesPersonaQuery, BeneficiosVigentesPersonaDto>
{
    public async Task<BeneficiosVigentesPersonaDto> Handle(
        ConsultarBeneficiosVigentesPersonaQuery request,
        CancellationToken cancellationToken)
    {
        var periodo = string.IsNullOrWhiteSpace(request.CodigoPeriodo)
            ? null
            : request.CodigoPeriodo.Trim();

        var beneficios = await consulta.ListarVigentesAsync(request.PersonaId, periodo, cancellationToken);
        return new BeneficiosVigentesPersonaDto(
            TieneBecaActiva: beneficios.Count > 0,
            ConsultadoEnUtc: reloj.AhoraUtc,
            Beneficios: beneficios);
    }
}
