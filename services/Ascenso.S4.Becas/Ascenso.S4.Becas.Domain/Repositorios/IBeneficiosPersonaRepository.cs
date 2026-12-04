using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Domain.Repositorios;

/// <summary>Repositorio de <see cref="BeneficiosPersona"/> para la regla C2 y excepción D-3.</summary>
public interface IBeneficiosPersonaRepository
{
    Task<BeneficiosPersona?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default);

    void Agregar(BeneficiosPersona beneficios);
}
