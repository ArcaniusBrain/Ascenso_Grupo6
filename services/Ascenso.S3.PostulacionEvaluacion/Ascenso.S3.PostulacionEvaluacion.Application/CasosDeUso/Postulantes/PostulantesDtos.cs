using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;

public sealed record PerfilPostulanteDto(
    Guid UsuarioId,
    string EstadoRegistro,
    string? Cedula,
    string? Correo,
    string? Telefono,
    Guid? UniversidadId,
    CondicionMatricula? Condicion,
    string? Carrera,
    string? PeriodoActual,
    decimal? IngresoFamiliar,
    string? MonedaIngreso,
    int? ComposicionFamiliar,
    bool SeccionPersonalAcademicaCompleta,
    bool SeccionSocioeconomicaCompleta,
    bool SeccionesCompletas,
    IReadOnlyList<string> CamposFaltantesPersonalAcademica,
    IReadOnlyList<string> CamposFaltantesSocioeconomica,
    IReadOnlyList<string> CamposFaltantes,
    string? MensajeFaltantesPersonalAcademica,
    string? MensajeFaltantesSocioeconomica,
    int Version,
    DateTimeOffset? ActualizadoEnUtc);

internal static class PostulanteMapper
{
    public const string EstadoActivo = "ACTIVO";
    public const string EstadoCompletandoRegistro = "COMPLETANDO_REGISTRO";

    public static PerfilPostulanteDto ADto(Postulante postulante) => new(
        UsuarioId: postulante.Id,
        EstadoRegistro: EstadoActivo,
        Cedula: postulante.Cedula.Numero,
        Correo: postulante.Contacto.Correo,
        Telefono: postulante.Contacto.Telefono,
        UniversidadId: postulante.UniversidadId,
        Condicion: postulante.Condicion,
        Carrera: postulante.PerfilAcademico.Carrera,
        PeriodoActual: postulante.PerfilAcademico.PeriodoActual?.Valor,
        IngresoFamiliar: postulante.DatosSocioeconomicos.IngresoFamiliar,
        MonedaIngreso: postulante.DatosSocioeconomicos.MonedaIngreso,
        ComposicionFamiliar: postulante.DatosSocioeconomicos.ComposicionFamiliar,
        SeccionPersonalAcademicaCompleta: postulante.SeccionPersonalAcademicaCompleta,
        SeccionSocioeconomicaCompleta: postulante.SeccionSocioeconomicaCompleta,
        SeccionesCompletas: postulante.SeccionesCompletas,
        CamposFaltantesPersonalAcademica: postulante.ObtenerCamposFaltantesSeccionPersonalAcademica(),
        CamposFaltantesSocioeconomica: postulante.ObtenerCamposFaltantesSeccionSocioeconomica(),
        CamposFaltantes: postulante.ObtenerCamposFaltantes(),
        MensajeFaltantesPersonalAcademica: postulante.ObtenerMensajeFaltantesSeccionPersonalAcademica(),
        MensajeFaltantesSocioeconomica: postulante.ObtenerMensajeFaltantesSeccionSocioeconomica(),
        Version: postulante.Version,
        ActualizadoEnUtc: postulante.ActualizadoEnUtc);

    public static PerfilPostulanteDto CompletandoRegistro(Guid usuarioId) => new(
        UsuarioId: usuarioId,
        EstadoRegistro: EstadoCompletandoRegistro,
        Cedula: null,
        Correo: null,
        Telefono: null,
        UniversidadId: null,
        Condicion: null,
        Carrera: null,
        PeriodoActual: null,
        IngresoFamiliar: null,
        MonedaIngreso: null,
        ComposicionFamiliar: null,
        SeccionPersonalAcademicaCompleta: false,
        SeccionSocioeconomicaCompleta: false,
        SeccionesCompletas: false,
        CamposFaltantesPersonalAcademica: [],
        CamposFaltantesSocioeconomica: [],
        CamposFaltantes: [],
        MensajeFaltantesPersonalAcademica: null,
        MensajeFaltantesSocioeconomica: null,
        Version: 0,
        ActualizadoEnUtc: null);
}
