using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;

public sealed record CriterioElegibilidadDto(
    TipoCriterioElegibilidad Tipo,
    OperadorCriterio Operador,
    string? Valor);

public sealed record DocumentoRequeridoDto(
    string? Nombre,
    bool Obligatorio);

public sealed record CicloPostulacionDto(
    Guid Id,
    Guid ProgramaId,
    string CodigoPeriodo,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    int CupoNuevos,
    bool Publicado,
    DateTimeOffset? FechaPublicacionUtc,
    int Version,
    IReadOnlyList<CriterioElegibilidadDto> Criterios,
    IReadOnlyList<DocumentoRequeridoDto> Documentos);

public sealed record ListaCiclosDto(
    IReadOnlyList<CicloPostulacionDto> Ciclos,
    string? Mensaje);

public sealed record VentanaCicloDto(
    Guid CicloId,
    bool AdmitePostulaciones,
    string CodigoEstado,
    string? Mensaje,
    bool InscripcionesUniversidadIniciadas,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    DateOnly? InicioInscripcionesUniversidad);

internal static class CicloPostulacionMapper
{
    public static CicloPostulacionDto ADto(CicloPostulacion ciclo) => new(
        ciclo.Id,
        ciclo.ProgramaId,
        ciclo.CodigoPeriodo.Valor,
        ciclo.FechaApertura,
        ciclo.FechaCierre,
        ciclo.CupoNuevos,
        ciclo.Publicado,
        ciclo.FechaPublicacionUtc,
        ciclo.Version,
        ciclo.Criterios.Select(c => new CriterioElegibilidadDto(c.Tipo, c.Operador, c.Valor)).ToArray(),
        ciclo.Documentos.Select(d => new DocumentoRequeridoDto(d.Nombre, d.Obligatorio)).ToArray());

    public static List<CriterioElegibilidad>? MapearCriterios(IReadOnlyList<CriterioElegibilidadDto>? criterios)
        => criterios is null
            ? null
            : criterios.Select(c => new CriterioElegibilidad(c.Tipo, c.Operador, c.Valor)).ToList();

    public static List<DocumentoRequerido>? MapearDocumentos(IReadOnlyList<DocumentoRequeridoDto>? documentos)
        => documentos is null
            ? null
            : documentos.Select(d => new DocumentoRequerido(d.Nombre, d.Obligatorio)).ToList();
}
