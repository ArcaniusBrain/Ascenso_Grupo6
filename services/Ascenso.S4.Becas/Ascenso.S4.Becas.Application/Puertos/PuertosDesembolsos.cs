using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Datos proyectados localmente en <c>s4_becas</c> para mostrar y validar el calendario de desembolsos (RF-19, HU-19.1).
/// </summary>
public sealed record ReferenciasCalendarioDto(
    string NombrePrograma,
    decimal? MontoPorPeriodoPrograma,
    ModalidadPago? ModalidadPrograma,
    string NombreBecario,
    string? NombreUniversidad);

/// <summary>
/// Puerto de consulta de referencias locales de programa, persona y universidad para el calendario de desembolsos (ADR-05).
/// </summary>
public interface IConsultaReferenciasCalendario
{
    Task<ReferenciasCalendarioDto?> ObtenerAsync(
        Guid programaId,
        Guid postulanteId,
        Guid? universidadId,
        CancellationToken ct = default);
}
