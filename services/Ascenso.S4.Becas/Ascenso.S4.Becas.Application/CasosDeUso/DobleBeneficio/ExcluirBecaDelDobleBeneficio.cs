using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.DobleBeneficio;

/// <summary>
/// Refleja en <see cref="BeneficiosPersona"/> que una beca de la persona cambió a un estado que ya no cuenta para la
/// regla de no doble beneficio (HU-16.1, S6). Hoy lo dispara <c>BecaRevocada.v1</c> (HU-22.1); RF-26 y RF-27 lo
/// reutilizarán para <c>BecaInactivada</c> y <c>BecaConcluida</c> (DDD_v3.3, tabla de eventos de dominio).
/// </summary>
public sealed record ExcluirBecaDelDobleBeneficioCommand(
    Guid BecaId,
    Guid PostulanteId,
    EstadoBeca NuevoEstado) : IRequest<Unit>;

/// <summary>
/// Handler delgado: carga el agregado, invoca el dominio y confirma en una transacción propia (lámina 34: una
/// transacción, un agregado; D-3 no aplica). No crea <c>RegistroDecision</c>: la decisión es la <c>REVOCACION</c> que
/// ya quedó registrada con la beca (ADR-12). Un conflicto de versión se propaga para que el consumidor reintente.
/// </summary>
public sealed class ExcluirBecaDelDobleBeneficioHandler(
    IBeneficiosPersonaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo) : IRequestHandler<ExcluirBecaDelDobleBeneficioCommand, Unit>
{
    public async Task<Unit> Handle(ExcluirBecaDelDobleBeneficioCommand request, CancellationToken cancellationToken)
    {
        var beneficios = await repositorio.ObtenerPorPostulanteAsync(request.PostulanteId, cancellationToken);

        // Becas sin aceptación registrada (anteriores a D-3 o sembradas): no hay beneficio que excluir.
        if (beneficios is null)
        {
            return Unit.Value;
        }

        beneficios.ReflejarEstadoBeca(request.BecaId, request.NuevoEstado);
        await unidadTrabajo.ConfirmarAsync([], cancellationToken);

        return Unit.Value;
    }
}
