using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>
/// Bandeja de suspensiones del coordinador (HU-21.3 paso 6): becas suspendidas de los programas que coordina, con la
/// marca de las que ya llegaron a su fecha de revisión en UTC-4 (R20). Es una consulta: no registra decisiones.
/// </summary>
public sealed record ListarSuspensionesVigentesQuery(ActorActual? Actor)
    : IRequest<IReadOnlyList<SuspensionVigenteProgramaDto>>;

public sealed class ListarSuspensionesVigentesHandler(IConsultaSuspensionesBeca consulta, IRelojNegocio reloj)
    : IRequestHandler<ListarSuspensionesVigentesQuery, IReadOnlyList<SuspensionVigenteProgramaDto>>
{
    public Task<IReadOnlyList<SuspensionVigenteProgramaDto>> Handle(
        ListarSuspensionesVigentesQuery request,
        CancellationToken cancellationToken) =>
        consulta.ListarSuspensionesVigentesAsync(
            PoliticaAutorizacionGestionBeca.ExigirProgramasCoordinados(request.Actor),
            reloj.HoyCaracas,
            cancellationToken);
}
