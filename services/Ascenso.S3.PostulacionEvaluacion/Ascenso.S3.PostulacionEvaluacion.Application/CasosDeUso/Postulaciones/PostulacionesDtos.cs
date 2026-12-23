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
    EstadoDocumentoCargado Estado,
    string? NombreArchivoOriginal = null,
    string? TipoMime = null,
    long? TamanoBytes = null,
    DateTimeOffset? CargadoEnUtc = null,
    string? MotivoRechazo = null,
    DateOnly? FechaLimiteResubida = null,
    DateTimeOffset? RechazadoEnUtc = null);

public sealed record MotivoNoElegibilidadDto(
    IReadOnlyList<string> CriteriosIncumplidos,
    string Resumen);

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
    Guid? CorrelationId = null,
    MotivoNoElegibilidadDto? MotivoNoElegibilidad = null);

public sealed record ListaDocumentosPostulacionDto(
    Guid PostulacionId,
    EstadoPostulacion EstadoPostulacion,
    bool Completa,
    IReadOnlyList<string> FaltantesObligatorios,
    string MensajeEstado,
    IReadOnlyList<DocumentoCargadoDto> Documentos);

public sealed record CargaDocumentoResultadoDto(
    Guid PostulacionId,
    EstadoPostulacion EstadoPostulacion,
    bool Completa,
    string MensajeEstado,
    DocumentoCargadoDto Documento,
    int Version);

public sealed record EnlaceDescargaDocumentoDto(
    Guid PostulacionId,
    Guid DocumentoId,
    string NombreDocumento,
    string? NombreArchivoOriginal,
    string UrlTemporal,
    DateTimeOffset ExpiraEnUtc);

public sealed record RechazoDocumentoResultadoDto(
    Guid PostulacionId,
    EstadoPostulacion EstadoPostulacion,
    DocumentoCargadoDto Documento,
    Guid CorrelationId,
    int Version);

public sealed record VerificacionElegibilidadResultadoDto(
    Guid PostulacionId,
    EstadoPostulacion Estado,
    bool Elegible,
    bool PendientePromedio,
    MotivoNoElegibilidadDto? MotivoNoElegibilidad,
    ViaDatosAcademicos ViaEntradaPromedio,
    string? OrigenPromedio,
    string? MensajeInformativo,
    Guid? CorrelationId,
    int Version);

public sealed record AnulacionNoElegibleResultadoDto(
    Guid PostulacionId,
    EstadoPostulacion Estado,
    Guid CorrelationId,
    int Version);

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
        Guid? correlationId = null,
        bool? incluirMotivoNoElegibilidad = null)
    {
        var copia = postulacion.CopiaPerfil;
        var socioeconomicos = incluirDatosSocioeconomicos
            ? new DatosSocioeconomicosDto(
                copia.IngresoFamiliar,
                copia.MonedaIngreso,
                copia.ComposicionFamiliar)
            : null;

        var mostrarMotivo = (incluirMotivoNoElegibilidad ?? incluirDatosSocioeconomicos)
            && postulacion.Estado == EstadoPostulacion.NoElegible
            && postulacion.MotivoNoElegibilidad is not null;

        var motivoDto = mostrarMotivo
            ? AMotivoDto(postulacion.MotivoNoElegibilidad!)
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
                .Select(ADocumentoDto)
                .ToArray(),
            Version: postulacion.Version,
            CorrelationId: correlationId,
            MotivoNoElegibilidad: motivoDto);
    }

    public static DocumentoCargadoDto ADocumentoDto(DocumentoCargado documento) => new(
        Id: documento.Id,
        Nombre: documento.Nombre,
        Obligatorio: documento.Obligatorio,
        Estado: documento.Estado,
        NombreArchivoOriginal: documento.NombreArchivoOriginal,
        TipoMime: documento.TipoMime,
        TamanoBytes: documento.TamanoBytes,
        CargadoEnUtc: documento.CargadoEnUtc,
        MotivoRechazo: documento.MotivoRechazo?.Texto,
        FechaLimiteResubida: documento.FechaLimiteResubida?.Fecha,
        RechazadoEnUtc: documento.RechazadoEnUtc);

    public static MotivoNoElegibilidadDto AMotivoDto(MotivoNoElegibilidad motivo) => new(
        CriteriosIncumplidos: motivo.CriteriosIncumplidos,
        Resumen: motivo.Resumen);

    public static string ConstruirMensajeCompletitud(IReadOnlyList<string> faltantesObligatorios)
    {
        if (faltantesObligatorios.Count == 0)
        {
            return "Tu postulación está completa.";
        }

        if (faltantesObligatorios.Count == 1)
        {
            return $"Tu postulación está incompleta. Falta 1 documento obligatorio: {faltantesObligatorios[0]}.";
        }

        return $"Tu postulación está incompleta. Faltan {faltantesObligatorios.Count} documentos obligatorios: {string.Join(", ", faltantesObligatorios)}.";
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
