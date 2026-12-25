using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;

public sealed record ConfiguracionNotificacionProgramaDto(
    Guid ProgramaId,
    bool CorreoActivo,
    IReadOnlyList<CanalNotificacionTipo> CanalesAdicionales,
    IReadOnlyList<CanalNotificacionTipo> CanalesActivos,
    IReadOnlyList<int> DiasAnticipacionRecordatorio,
    int Version,
    DateTimeOffset? ActualizadoEnUtc);

public sealed record ObtenerConfiguracionNotificacionesQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId) : IRequest<ConfiguracionNotificacionProgramaDto>;

public sealed class ObtenerConfiguracionNotificacionesHandler
    : IRequestHandler<ObtenerConfiguracionNotificacionesQuery, ConfiguracionNotificacionProgramaDto>
{
    private readonly IRepositorioNotificaciones _repositorio;

    public ObtenerConfiguracionNotificacionesHandler(IRepositorioNotificaciones repositorio) =>
        _repositorio = repositorio;

    public async Task<ConfiguracionNotificacionProgramaDto> Handle(
        ObtenerConfiguracionNotificacionesQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            request.ProgramaId);

        var config = await _repositorio.ObtenerConfiguracionPorProgramaAsync(request.ProgramaId, cancellationToken);
        if (config is null)
        {
            return new ConfiguracionNotificacionProgramaDto(
                request.ProgramaId,
                CorreoActivo: true,
                CanalesAdicionales: [],
                CanalesActivos: [CanalNotificacionTipo.Correo],
                DiasAnticipacionRecordatorio: [],
                Version: 0,
                ActualizadoEnUtc: null);
        }

        return Mapear(config);
    }

    internal static ConfiguracionNotificacionProgramaDto Mapear(ConfiguracionNotificacionPrograma config) =>
        new(
            config.ProgramaId,
            CorreoActivo: true,
            config.CanalesAdicionales.ToArray(),
            config.ObtenerCanalesActivos(),
            config.DiasAnticipacionRecordatorio.ToArray(),
            config.Version,
            config.ActualizadoEnUtc);
}

public sealed record ActualizarCanalesNotificacionCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId,
    bool IncluirCorreo,
    IReadOnlyCollection<CanalNotificacionTipo>? CanalesAdicionales)
    : IRequest<ConfiguracionNotificacionProgramaDto>;

public sealed class ActualizarCanalesNotificacionHandler
    : IRequestHandler<ActualizarCanalesNotificacionCommand, ConfiguracionNotificacionProgramaDto>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IRepositorioCorrelacionNotificaciones _correlacion;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ActualizarCanalesNotificacionHandler(
        IRepositorioNotificaciones repositorio,
        IRepositorioCorrelacionNotificaciones correlacion,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _correlacion = correlacion;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ConfiguracionNotificacionProgramaDto> Handle(
        ActualizarCanalesNotificacionCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            request.ProgramaId);

        var ahoraUtc = _reloj.AhoraUtc;
        var config = await _repositorio.ObtenerConfiguracionPorProgramaAsync(request.ProgramaId, cancellationToken);
        var esNueva = config is null;
        config ??= ConfiguracionNotificacionPrograma.CrearPorDefecto(request.ProgramaId, ahoraUtc);

        config.ActualizarCanales(request.IncluirCorreo, request.CanalesAdicionales, ahoraUtc);

        if (esNueva)
        {
            await _repositorio.AgregarConfiguracionAsync(config, cancellationToken);
        }

        await _correlacion.RegistrarCoordinadorDeProgramaAsync(
            request.ProgramaId,
            request.Actor.UsuarioId,
            ahoraUtc,
            cancellationToken);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return ObtenerConfiguracionNotificacionesHandler.Mapear(config);
    }
}

public sealed record ActualizarRecordatoriosProgramaCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId,
    IReadOnlyCollection<int>? DiasAnticipacion)
    : IRequest<ConfiguracionNotificacionProgramaDto>;

public sealed class ActualizarRecordatoriosProgramaHandler
    : IRequestHandler<ActualizarRecordatoriosProgramaCommand, ConfiguracionNotificacionProgramaDto>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IRepositorioCorrelacionNotificaciones _correlacion;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ActualizarRecordatoriosProgramaHandler(
        IRepositorioNotificaciones repositorio,
        IRepositorioCorrelacionNotificaciones correlacion,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _correlacion = correlacion;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ConfiguracionNotificacionProgramaDto> Handle(
        ActualizarRecordatoriosProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            request.ProgramaId);

        var ahoraUtc = _reloj.AhoraUtc;
        var config = await _repositorio.ObtenerConfiguracionPorProgramaAsync(request.ProgramaId, cancellationToken);
        var esNueva = config is null;
        config ??= ConfiguracionNotificacionPrograma.CrearPorDefecto(request.ProgramaId, ahoraUtc);

        config.ActualizarDiasAnticipacion(request.DiasAnticipacion, ahoraUtc);

        if (esNueva)
        {
            await _repositorio.AgregarConfiguracionAsync(config, cancellationToken);
        }

        await _correlacion.RegistrarCoordinadorDeProgramaAsync(
            request.ProgramaId,
            request.Actor.UsuarioId,
            ahoraUtc,
            cancellationToken);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return ObtenerConfiguracionNotificacionesHandler.Mapear(config);
    }
}
