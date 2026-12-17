using Ascenso.S4.Becas.Application.CasosDeUso.DobleBeneficio;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;
using Xunit;

namespace Ascenso.S4.Becas.UnitTests;

/// <summary>
/// Pruebas del handler <see cref="ExcluirBecaDelDobleBeneficioHandler"/> (HU-16.1, S6, HU-22.1).
/// </summary>
public sealed class ExcluirBecaDelDobleBeneficioHandlerTests
{
    private static BeneficiosPersona PersonaConBeca(Guid postulanteId, Guid becaId) =>
        new(
            Guid.NewGuid(),
            postulanteId,
            [
                new BeneficioVigente(
                    Guid.NewGuid(), becaId, Guid.NewGuid(), Guid.NewGuid(),
                    Alcance.Completo, new CodigoPeriodo("2026-2"), new Dinero(1000m, "USD"), true)
            ]);

    [Fact]
    public async Task Revocada_ApagaElBeneficioYConfirmaUnaVezSinDecisionNiEventos()
    {
        var postulanteId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var persona = PersonaConBeca(postulanteId, becaId);
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ExcluirBecaDelDobleBeneficioHandler(new BeneficiosPersonaRepositoryEnMemoria(persona), unidad);

        await handler.Handle(
            new ExcluirBecaDelDobleBeneficioCommand(becaId, postulanteId, EstadoBeca.Revocada), CancellationToken.None);

        Assert.False(Assert.Single(persona.Beneficios).CuentaComoActiva);
        Assert.Equal(1, unidad.ConfirmacionesSinDecision);
        Assert.Empty(unidad.Decisiones);
        Assert.Empty(unidad.Eventos);
    }

    [Fact]
    public async Task PersonaSinBeneficiosRegistrados_TerminaSinConfirmarNiFallar()
    {
        var unidad = new UnidadTrabajoEnMemoria();
        var handler = new ExcluirBecaDelDobleBeneficioHandler(new BeneficiosPersonaRepositoryEnMemoria(), unidad);

        await handler.Handle(
            new ExcluirBecaDelDobleBeneficioCommand(Guid.NewGuid(), Guid.NewGuid(), EstadoBeca.Revocada),
            CancellationToken.None);

        Assert.Equal(0, unidad.ConfirmacionesSinDecision);
    }

    [Fact]
    public async Task ConflictoDeVersion_SePropagaParaQueElConsumidorReintente()
    {
        var postulanteId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var unidad = new UnidadTrabajoEnMemoria { SimularConflicto = true };
        var handler = new ExcluirBecaDelDobleBeneficioHandler(
            new BeneficiosPersonaRepositoryEnMemoria(PersonaConBeca(postulanteId, becaId)), unidad);

        await Assert.ThrowsAsync<ExcepcionConflictoConcurrencia>(() => handler.Handle(
            new ExcluirBecaDelDobleBeneficioCommand(becaId, postulanteId, EstadoBeca.Revocada),
            CancellationToken.None));
    }
}
