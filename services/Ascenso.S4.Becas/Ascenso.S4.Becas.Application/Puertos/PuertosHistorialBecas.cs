using Ascenso.S4.Becas.Application.CasosDeUso.HistorialBecas;
using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.Puertos;

public sealed record PersonaReferenciaDto(Guid PersonaId, string Cedula, string NombreCompleto);

public sealed record ProgramaReferenciaDto(Guid ProgramaId, string Nombre, Alcance Alcance);

public interface IConsultaHistorialBecas
{
    Task<PersonaReferenciaDto?> ObtenerPersonaPorCedulaAsync(string cedulaNormalizada, CancellationToken cancellationToken);
    Task<IReadOnlyList<BecaHistorialItemDto>> ListarPorPersonaIdAsync(Guid personaId, CancellationToken cancellationToken);
    Task<ProgramaReferenciaDto?> ObtenerProgramaAsync(Guid programaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BecaHistorialItemDto>> ListarPorProgramaAsync(Guid programaId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BecaHistorialItemDto>> ListarPorPeriodoAsync(string periodoNormalizado, CancellationToken cancellationToken);
}
