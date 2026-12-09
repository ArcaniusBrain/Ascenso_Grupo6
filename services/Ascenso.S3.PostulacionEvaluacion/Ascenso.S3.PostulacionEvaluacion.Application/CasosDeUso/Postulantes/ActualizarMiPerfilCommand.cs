using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;

/// <summary>
/// Actualiza parcialmente una o ambas secciones del perfil del postulante autenticado (HU-01.1, R1).
/// Valida universidad aliada en S2 y unicidad de cédula en S3.
/// </summary>
public sealed record ActualizarMiPerfilCommand(
    ActorActual Actor,
    string? Cedula = null,
    string? Correo = null,
    string? Telefono = null,
    Guid? UniversidadId = null,
    CondicionMatricula? Condicion = null,
    string? Carrera = null,
    string? PeriodoActual = null,
    decimal? IngresoFamiliar = null,
    string? MonedaIngreso = null,
    int? ComposicionFamiliar = null) : IRequest<PerfilPostulanteDto>;

public sealed class ActualizarMiPerfilHandler : IRequestHandler<ActualizarMiPerfilCommand, PerfilPostulanteDto>
{
    public const string MensajeUniversidadNoAliada =
        "Solo pueden postular estudiantes matriculados o admitidos en una universidad aliada.";

    public const string MensajeCedulaDuplicada =
        "Ya existe una cuenta registrada con esta cédula.";

    private readonly IPostulanteRepository _postulanteRepo;
    private readonly IConsultorCatalogoS2 _catalogoS2;
    private readonly IRelojNegocio _reloj;

    public ActualizarMiPerfilHandler(
        IPostulanteRepository postulanteRepo,
        IConsultorCatalogoS2 catalogoS2,
        IRelojNegocio reloj)
    {
        _postulanteRepo = postulanteRepo;
        _catalogoS2 = catalogoS2;
        _reloj = reloj;
    }

    public async Task<PerfilPostulanteDto> Handle(ActualizarMiPerfilCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionPostulaciones.ExigirPostulante(
            request.Actor,
            "ACCESO_DENEGADO_PERFIL",
            "Solo un postulante puede actualizar su perfil.");

        var postulante = await _postulanteRepo.ObtenerPorIdAsync(request.Actor.UsuarioId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "Tu registro de postulante aún se está completando. Intenta nuevamente en unos segundos.",
                "POSTULANTE_COMPLETANDO_REGISTRO");

        Cedula? nuevaCedula = null;
        if (!string.IsNullOrWhiteSpace(request.Cedula))
        {
            nuevaCedula = new Cedula(request.Cedula);
            var existeDuplicada = await _postulanteRepo.ExisteCedulaAsync(
                nuevaCedula.Numero,
                excluirPostulanteId: postulante.Id,
                ct: cancellationToken);

            if (existeDuplicada)
            {
                throw new ExcepcionDeDominio(MensajeCedulaDuplicada, "CEDULA_DUPLICADA");
            }
        }

        CodigoPeriodo? nuevoPeriodo = null;
        if (!string.IsNullOrWhiteSpace(request.PeriodoActual))
        {
            nuevoPeriodo = new CodigoPeriodo(request.PeriodoActual);
        }

        if (request.UniversidadId.HasValue)
        {
            if (request.UniversidadId.Value == Guid.Empty)
            {
                throw new ExcepcionDeDominio(MensajeUniversidadNoAliada, "UNIVERSIDAD_NO_ALIADA");
            }

            var periodoConsulta = nuevoPeriodo?.Valor
                ?? postulante.PerfilAcademico.PeriodoActual?.Valor
                ?? string.Empty;

            var universidad = await _catalogoS2.ObtenerUniversidadAliadaAsync(
                request.UniversidadId.Value,
                periodoConsulta,
                cancellationToken);

            if (universidad is null || !universidad.Activa)
            {
                throw new ExcepcionDeDominio(MensajeUniversidadNoAliada, "UNIVERSIDAD_NO_ALIADA");
            }
        }

        Contacto? nuevoContacto = null;
        if (request.Correo is not null || request.Telefono is not null)
        {
            nuevoContacto = new Contacto(
                request.Correo ?? postulante.Contacto.Correo,
                request.Telefono ?? postulante.Contacto.Telefono);
        }

        var ahoraUtc = _reloj.AhoraUtc;

        var actualizaPersonalAcademica =
            nuevaCedula is not null ||
            nuevoContacto is not null ||
            request.UniversidadId.HasValue ||
            request.Condicion.HasValue ||
            request.Carrera is not null ||
            nuevoPeriodo is not null;

        if (actualizaPersonalAcademica)
        {
            postulante.ActualizarSeccionPersonalAcademica(
                ahoraUtc,
                cedula: nuevaCedula,
                contacto: nuevoContacto,
                universidadId: request.UniversidadId,
                condicion: request.Condicion,
                carrera: request.Carrera,
                periodoActual: nuevoPeriodo);
        }

        var actualizaSocioeconomica =
            request.IngresoFamiliar.HasValue ||
            !string.IsNullOrWhiteSpace(request.MonedaIngreso) ||
            request.ComposicionFamiliar.HasValue;

        if (actualizaSocioeconomica)
        {
            postulante.ActualizarSeccionSocioeconomica(
                ahoraUtc,
                ingresoFamiliar: request.IngresoFamiliar,
                monedaIngreso: request.MonedaIngreso,
                composicionFamiliar: request.ComposicionFamiliar);
        }

        await _postulanteRepo.GuardarCambiosAsync(cancellationToken);

        return PostulanteMapper.ADto(postulante);
    }
}
