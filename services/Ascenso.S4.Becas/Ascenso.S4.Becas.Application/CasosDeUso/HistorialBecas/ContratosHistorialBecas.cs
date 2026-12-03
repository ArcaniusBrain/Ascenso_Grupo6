using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Servicios;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.HistorialBecas;

public sealed record ConsultarHistorialBecasQuery(
    RolHistorialBecas RolActor,
    string? CedulaActor,
    string? CedulaConsultada,
    Guid? ProgramaId,
    string? Periodo) : IRequest<HistorialBecasResultado>;

/// <summary>
/// Elemento del historial de becas. Excluye intencionalmente todo dato socioeconómico (HU-18.1).
/// </summary>
public sealed record BecaHistorialItemDto(
    Guid BecaId,
    Guid PostulanteId,
    string NombrePostulante,
    string CedulaPostulante,
    Guid ProgramaId,
    string NombrePrograma,
    string Alcance,
    string Periodo,
    decimal MontoPeriodo,
    string Moneda,
    string Estado,
    bool CuentaComoActiva);

public sealed record HistorialBecasResultado(
    bool Autorizado,
    bool NoEncontrado,
    bool CriterioInvalido,
    string? Mensaje,
    IReadOnlyList<BecaHistorialItemDto> Items)
{
    public static HistorialBecasResultado Denegado(string mensaje) =>
        new(false, false, false, mensaje, []);

    public static HistorialBecasResultado RecursoNoEncontrado(string mensaje) =>
        new(true, true, false, mensaje, []);

    public static HistorialBecasResultado Invalido(string mensaje) =>
        new(true, false, true, mensaje, []);

    public static HistorialBecasResultado Exito(IReadOnlyList<BecaHistorialItemDto> items, string? mensaje = null) =>
        new(true, false, false, mensaje, items);
}
