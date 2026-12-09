using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

public sealed record DatosSocioeconomicosDto(
    decimal IngresoFamiliar,
    string MonedaIngreso,
    int ComposicionFamiliar);

public sealed record CopiaPerfilDto(
    DateTimeOffset TomadaEnUtc,
    Guid UniversidadId,
    CondicionMatricula Condicion,
    string Carrera,
    string PeriodoActual,
    DatosSocioeconomicosDto? DatosSocioeconomicos);

public sealed record DocumentoCargadoDto(
    Guid Id,
    string Nombre,
    bool Obligatorio,
    EstadoDocumentoCargado Estado);

public sealed record PostulacionDto(
    Guid Id,
    Guid PostulanteId,
    Guid CicloId,
    Guid ProgramaId,
    string CodigoPeriodo,
    EstadoPostulacion Estado,
    DateTimeOffset FechaPostulacionUtc,
    DateTimeOffset? FechaRetiroUtc,
    MotivoRetiro? MotivoRetiro,
    string? JustificacionRetiro,
    Guid? OfertaPendienteId,
    CopiaPerfilDto CopiaPerfil,
    IReadOnlyList<DocumentoCargadoDto> Documentos,
    int Version,
    Guid? CorrelationId = null);

public sealed record RetiroPostulacionResultadoDto(
    Guid Id,
    EstadoPostulacion Estado,
    DateTimeOffset? FechaRetiroUtc,
    MotivoRetiro? MotivoRetiro,
    Guid CorrelationId,
    int Version,
    bool RetiroEjecutado);

public sealed record PostulacionRetiradaResumenDto(
    Guid Id,
    Guid PostulanteId,
    Guid CicloId,
    Guid ProgramaId,
    string CodigoPeriodo,
    EstadoPostulacion Estado,
    DateTimeOffset? FechaRetiroUtc,
    MotivoRetiro? MotivoRetiro,
    string? JustificacionRetiro);

public sealed record ListaRetirosCicloDto(
    Guid CicloId,
    IReadOnlyList<PostulacionRetiradaResumenDto> Retiros,
    string? Mensaje);

internal static class PostulacionMapper
{
    public static PostulacionDto ADto(
        Postulacion postulacion,
        bool incluirDatosSocioeconomicos,
        Guid? correlationId = null)
    {
        var copia = postulacion.CopiaPerfil;
        var socioeconomicos = incluirDatosSocioeconomicos
            ? new DatosSocioeconomicosDto(
                copia.IngresoFamiliar,
                copia.MonedaIngreso,
                copia.ComposicionFamiliar)
            : null;

        return new PostulacionDto(
            Id: postulacion.Id,
            PostulanteId: postulacion.PostulanteId,
            CicloId: postulacion.CicloId,
            ProgramaId: postulacion.ProgramaId,
            CodigoPeriodo: postulacion.CodigoPeriodo.Valor,
            Estado: postulacion.Estado,
            FechaPostulacionUtc: postulacion.FechaPostulacionUtc,
            FechaRetiroUtc: postulacion.FechaRetiroUtc,
            MotivoRetiro: postulacion.MotivoRetiro,
            JustificacionRetiro: postulacion.JustificacionRetiro,
            OfertaPendienteId: postulacion.OfertaPendienteId,
            CopiaPerfil: new CopiaPerfilDto(
                TomadaEnUtc: copia.TomadaEnUtc,
                UniversidadId: copia.UniversidadId,
                Condicion: copia.Condicion,
                Carrera: copia.Carrera,
                PeriodoActual: copia.PeriodoActual.Valor,
                DatosSocioeconomicos: socioeconomicos),
            Documentos: postulacion.Documentos
                .Select(d => new DocumentoCargadoDto(d.Id, d.Nombre, d.Obligatorio, d.Estado))
                .ToArray(),
            Version: postulacion.Version,
            CorrelationId: correlationId);
    }

    public static PostulacionRetiradaResumenDto AResumenRetiro(Postulacion postulacion) => new(
        Id: postulacion.Id,
        PostulanteId: postulacion.PostulanteId,
        CicloId: postulacion.CicloId,
        ProgramaId: postulacion.ProgramaId,
        CodigoPeriodo: postulacion.CodigoPeriodo.Valor,
        Estado: postulacion.Estado,
        FechaRetiroUtc: postulacion.FechaRetiroUtc,
        MotivoRetiro: postulacion.MotivoRetiro,
        JustificacionRetiro: postulacion.JustificacionRetiro);
}
