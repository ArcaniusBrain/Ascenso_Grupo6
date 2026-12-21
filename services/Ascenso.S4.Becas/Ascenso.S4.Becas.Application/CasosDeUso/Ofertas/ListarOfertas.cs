using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>
/// Ofertas del titular para «Mis ofertas» (<c>GET /api/v1/ofertas/mias</c>, HU-15.1 flujo paso 8; design D4 de
/// mostrar-ofertas-compromiso-historial). Solo lectura.
/// </summary>
public sealed record ListarMisOfertasQuery(ActorActual? Actor) : IRequest<IReadOnlyList<OfertaPropiaDto>>;

public sealed class ListarMisOfertasHandler(
    IConsultaListadosOfertas consulta,
    IRelojNegocio reloj) : IRequestHandler<ListarMisOfertasQuery, IReadOnlyList<OfertaPropiaDto>>
{
    public async Task<IReadOnlyList<OfertaPropiaDto>> Handle(ListarMisOfertasQuery request, CancellationToken cancellationToken)
    {
        OfertasComun.ValidarAutenticado(request.Actor);
        var actor = request.Actor!;
        if (!OfertasComun.TieneRol(actor, "POSTULANTE") && !OfertasComun.TieneRol(actor, "BECARIO"))
        {
            throw new ExcepcionDeDominio(OfertasComun.MensajeAccesoDenegadoListado, "ACCESO_DENEGADO_OFERTA");
        }

        var ahoraUtc = reloj.AhoraUtc;
        var ofertas = await consulta.ListarPorPostulanteAsync(actor.UsuarioId, cancellationToken);

        return ofertas
            .Select(o =>
            {
                var estado = OfertasComun.EstadoVisible(o.Oferta, ahoraUtc);
                return new OfertaPropiaDto(
                    o.Oferta.Id,
                    o.Oferta.ProgramaId,
                    o.NombrePrograma,
                    o.Oferta.Periodo.Valor,
                    o.Oferta.FechaLimite.Fecha,
                    estado,
                    PuedeResponder: estado == nameof(EstadoOferta.Pendiente));
            })
            // Pendientes primero; luego por fecha límite, de la más reciente a la más antigua.
            .OrderByDescending(o => o.Estado == nameof(EstadoOferta.Pendiente))
            .ThenByDescending(o => o.FechaLimite)
            .ThenBy(o => o.OfertaId)
            .ToList();
    }
}

/// <summary>
/// Postulaciones seleccionadas de un programa con la situación de su oferta, para la bandeja del coordinador
/// (<c>GET /api/v1/ofertas/candidatas?programaId=</c>, HU-15.1 flujo paso 1 y Escenarios 7 y 8, HU-15.2 Escenario 1).
/// Solo lectura.
/// </summary>
public sealed record ListarPostulacionesCandidatasQuery(ActorActual? Actor, Guid ProgramaId)
    : IRequest<IReadOnlyList<PostulacionCandidataDto>>;

public sealed class ListarPostulacionesCandidatasHandler(
    IConsultaListadosOfertas consulta,
    IRelojNegocio reloj) : IRequestHandler<ListarPostulacionesCandidatasQuery, IReadOnlyList<PostulacionCandidataDto>>
{
    public async Task<IReadOnlyList<PostulacionCandidataDto>> Handle(
        ListarPostulacionesCandidatasQuery request,
        CancellationToken cancellationToken)
    {
        OfertasComun.ExigirCoordinadorDePrograma(request.Actor, request.ProgramaId);

        var ahoraUtc = reloj.AhoraUtc;
        var candidatas = await consulta.ListarCandidatasPorProgramaAsync(request.ProgramaId, cancellationToken);

        return candidatas
            .Select(c =>
            {
                var ultima = UltimaOferta(c.Ofertas);
                // Mismo criterio que la emisión (EmitirOfertaHandler): solo En evaluación y sin una oferta pendiente
                // (aunque esté vencida y la tarea de expiración aún no la procese) ni aceptada.
                var puedeGenerar =
                    string.Equals(c.Seleccion.EstadoPostulacion, "EnEvaluacion", StringComparison.OrdinalIgnoreCase)
                    && !c.Ofertas.Any(o => o.Estado is EstadoOferta.Pendiente or EstadoOferta.Aceptada);

                return new PostulacionCandidataDto(
                    c.Seleccion.PostulacionId,
                    c.Seleccion.PostulanteId,
                    c.NombrePostulante,
                    c.Cedula,
                    c.Seleccion.CicloId,
                    c.Seleccion.CodigoPeriodo,
                    c.Seleccion.EstadoPostulacion,
                    c.Seleccion.OrigenSeleccion,
                    ultima is null
                        ? null
                        : new OfertaDePostulacionDto(ultima.Id, OfertasComun.EstadoVisible(ultima, ahoraUtc), ultima.FechaLimite.Fecha),
                    puedeGenerar);
            })
            .OrderBy(c => c.NombrePostulante is null)
            .ThenBy(c => c.NombrePostulante, StringComparer.CurrentCulture)
            .ThenBy(c => c.PostulacionId)
            .ToList();
    }

    /// <summary>La oferta pendiente o, si no hay, la de fecha límite más reciente (design D4).</summary>
    private static Oferta? UltimaOferta(IReadOnlyList<Oferta> ofertas) =>
        ofertas.FirstOrDefault(o => o.Estado == EstadoOferta.Pendiente)
        ?? ofertas.OrderByDescending(o => o.FechaLimite.Fecha).FirstOrDefault();
}
