using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consultas;

public sealed record CrearConsultaCommand(
    ActorSolicitudComunicaciones Actor,
    string Asunto,
    string Mensaje,
    SujetoConsultaDto? Sujeto = null,
    Guid? ProgramaId = null) : IRequest<DetalleConsultaDto>;

public sealed record ListarConsultasQuery(
    ActorSolicitudComunicaciones Actor,
    EstadoConsulta? Estado = null,
    Guid? ProgramaId = null,
    int Pagina = 1,
    int TamanoPagina = 20) : IRequest<BandejaConsultasPaginadaDto>;

public sealed record ObtenerConsultaQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ConsultaId) : IRequest<DetalleConsultaDto>;

public sealed record ResponderConsultaCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ConsultaId,
    string Texto,
    int? VersionEsperada = null) : IRequest<DetalleConsultaDto>;

public sealed record CerrarConsultaCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ConsultaId,
    int? VersionEsperada = null) : IRequest<DetalleConsultaDto>;

public sealed record ListarReferenciasPropiasQuery(
    ActorSolicitudComunicaciones Actor) : IRequest<IReadOnlyList<ReferenciaConsultaDto>>;

internal static class MapeoConsultas
{
    public static MensajeConsultaDto MapearMensaje(MensajeConsulta m) =>
        new(m.Id, m.AutorUsuarioId, m.AutorRol, m.Texto, m.EnviadoEnUtc);

    public static SujetoConsultaDto? MapearSujeto(SujetoOpcional? s) =>
        s is null ? null : new SujetoConsultaDto(s.Tipo, s.ReferenciaId);

    public static ResumenConsultaDto MapearResumen(Consulta c) =>
        new(
            c.Id,
            c.AutorUsuarioId,
            c.ProgramaId,
            c.Asunto,
            c.Estado,
            MapearSujeto(c.Sujeto),
            c.Version,
            c.CreadaEnUtc,
            c.ActualizadaEnUtc,
            c.CerradaEnUtc,
            c.Mensajes.Count);

    public static DetalleConsultaDto MapearDetalle(Consulta c) =>
        new(
            c.Id,
            c.AutorUsuarioId,
            c.ProgramaId,
            c.Asunto,
            c.Estado,
            MapearSujeto(c.Sujeto),
            c.Version,
            c.CreadaEnUtc,
            c.ActualizadaEnUtc,
            c.CerradaEnUtc,
            c.Mensajes
                .OrderBy(m => m.EnviadoEnUtc)
                .Select(MapearMensaje)
                .ToList());
}

public sealed class CrearConsultaHandler : IRequestHandler<CrearConsultaCommand, DetalleConsultaDto>
{
    private readonly IRepositorioConsultas _repositorio;
    private readonly IConsultaReferenciasConsultas _referencias;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly INotificadorTiempoRealConsultas _notificador;
    private readonly IRelojNegocio _reloj;

    public CrearConsultaHandler(
        IRepositorioConsultas repositorio,
        IConsultaReferenciasConsultas referencias,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        INotificadorTiempoRealConsultas notificador,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _referencias = referencias;
        _unidadTrabajo = unidadTrabajo;
        _notificador = notificador;
        _reloj = reloj;
    }

    public async Task<DetalleConsultaDto> Handle(CrearConsultaCommand request, CancellationToken ct)
    {
        PoliticaAccesoConsultas.ExigirAutenticado(request.Actor.UsuarioId);

        var referenciasPropias = await _referencias.ListarReferenciasPorUsuarioAsync(request.Actor.UsuarioId, ct);
        PoliticaAccesoConsultas.ExigirElegibilidadParaCrear(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            referenciasPropias.Count);

        SujetoOpcional? sujeto = null;
        Guid programaId;

        if (request.Sujeto is not null)
        {
            sujeto = SujetoOpcional.Crear(request.Sujeto.Tipo, request.Sujeto.ReferenciaId);
            var referencia = await _referencias.ObtenerReferenciaAsync(sujeto.Tipo, sujeto.ReferenciaId, ct);
            if (referencia is null)
            {
                throw new ExcepcionDeDominio(
                    "La postulación o beca indicada no existe.",
                    "REFERENCIA_NO_ENCONTRADA");
            }

            PoliticaAccesoConsultas.ExigirReferenciaPropia(request.Actor.UsuarioId, referencia.TitularUsuarioId);
            programaId = referencia.ProgramaId;
        }
        else
        {
            var programasPropios = referenciasPropias
                .Select(r => r.ProgramaId)
                .Where(p => p != Guid.Empty)
                .Distinct()
                .ToList();

            if (request.ProgramaId is { } programaExplicito && programaExplicito != Guid.Empty)
            {
                if (!programasPropios.Contains(programaExplicito))
                {
                    throw new ExcepcionDeDominio(
                        "No tienes postulaciones ni becas registradas en el programa indicado.",
                        PoliticaAccesoConsultas.CodigoAccesoDenegado);
                }

                programaId = programaExplicito;
            }
            else if (programasPropios.Count == 1)
            {
                programaId = programasPropios[0];
            }
            else
            {
                throw new ExcepcionDeDominio(
                    "Indica el programa o la postulación/beca asociada a tu consulta.",
                    "PROGRAMA_REQUERIDO_CONSULTA");
            }
        }

        var consulta = Consulta.Crear(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            programaId,
            request.Asunto,
            request.Mensaje,
            sujeto,
            _reloj.AhoraUtc);

        await _repositorio.AgregarAsync(consulta, ct);
        await _unidadTrabajo.GuardarCambiosAsync(ct);

        var primerMensaje = consulta.Mensajes.First();
        await _notificador.NotificarConsultaCreadaAsync(
            new AvisoConsultaTiempoRealDto(
                "ConsultaCreada",
                consulta.Id,
                consulta.AutorUsuarioId,
                consulta.ProgramaId,
                consulta.Estado,
                consulta.Version,
                consulta.ActualizadaEnUtc,
                MapeoConsultas.MapearMensaje(primerMensaje)),
            ct);

        return MapeoConsultas.MapearDetalle(consulta);
    }
}

public sealed class ListarReferenciasPropiasHandler
    : IRequestHandler<ListarReferenciasPropiasQuery, IReadOnlyList<ReferenciaConsultaDto>>
{
    private readonly IConsultaReferenciasConsultas _referencias;

    public ListarReferenciasPropiasHandler(IConsultaReferenciasConsultas referencias)
    {
        _referencias = referencias;
    }

    public async Task<IReadOnlyList<ReferenciaConsultaDto>> Handle(
        ListarReferenciasPropiasQuery request,
        CancellationToken ct)
    {
        PoliticaAccesoConsultas.ExigirAutenticado(request.Actor.UsuarioId);
        var propias = await _referencias.ListarReferenciasPorUsuarioAsync(request.Actor.UsuarioId, ct);
        return propias
            .Where(r => r.TitularUsuarioId == request.Actor.UsuarioId)
            .ToList();
    }
}

public sealed class ListarConsultasHandler : IRequestHandler<ListarConsultasQuery, BandejaConsultasPaginadaDto>
{
    private readonly IRepositorioConsultas _repositorio;

    public ListarConsultasHandler(IRepositorioConsultas repositorio)
    {
        _repositorio = repositorio;
    }

    public async Task<BandejaConsultasPaginadaDto> Handle(ListarConsultasQuery request, CancellationToken ct)
    {
        PoliticaAccesoConsultas.ExigirAutenticado(request.Actor.UsuarioId);

        if (request.Pagina < 1 || request.TamanoPagina < 1 || request.TamanoPagina > 100)
        {
            throw new ExcepcionDeDominio(
                "Los parámetros de paginación deben ser mayores a cero y hasta 100 elementos por página.",
                "PAGINACION_INVALIDA");
        }

        if (PoliticaAccesoConsultas.EsCoordinador(request.Actor.Rol))
        {
            var programas = request.Actor.ProgramasAsignados ?? [];
            if (request.ProgramaId.HasValue && !programas.Contains(request.ProgramaId.Value))
            {
                throw new ExcepcionDeDominio(
                    PoliticaAccesoConsultas.MensajeAccesoDenegadoPrograma,
                    PoliticaAccesoConsultas.CodigoAccesoDenegado);
            }

            if (programas.Count == 0)
            {
                return new BandejaConsultasPaginadaDto([], request.Pagina, request.TamanoPagina, 0);
            }

            var (itemsCoord, totalCoord) = await _repositorio.ListarPorProgramasAsync(
                programas,
                request.Estado,
                request.ProgramaId,
                request.Pagina,
                request.TamanoPagina,
                ct);

            return new BandejaConsultasPaginadaDto(
                itemsCoord.Select(MapeoConsultas.MapearResumen).ToList(),
                request.Pagina,
                request.TamanoPagina,
                totalCoord);
        }

        if (PoliticaAccesoConsultas.EsPostulanteOBecario(request.Actor.Rol))
        {
            var (itemsAutor, totalAutor) = await _repositorio.ListarPorAutorAsync(
                request.Actor.UsuarioId,
                request.Estado,
                request.ProgramaId,
                request.Pagina,
                request.TamanoPagina,
                ct);

            return new BandejaConsultasPaginadaDto(
                itemsAutor.Select(MapeoConsultas.MapearResumen).ToList(),
                request.Pagina,
                request.TamanoPagina,
                totalAutor);
        }

        throw new ExcepcionDeDominio(
            PoliticaAccesoConsultas.MensajeAccesoDenegadoPrograma,
            PoliticaAccesoConsultas.CodigoAccesoDenegado);
    }
}

public sealed class ObtenerConsultaHandler : IRequestHandler<ObtenerConsultaQuery, DetalleConsultaDto>
{
    private readonly IRepositorioConsultas _repositorio;

    public ObtenerConsultaHandler(IRepositorioConsultas repositorio)
    {
        _repositorio = repositorio;
    }

    public async Task<DetalleConsultaDto> Handle(ObtenerConsultaQuery request, CancellationToken ct)
    {
        PoliticaAccesoConsultas.ExigirAutenticado(request.Actor.UsuarioId);

        var consulta = await _repositorio.ObtenerPorIdAsync(request.ConsultaId, ct)
            ?? throw new ExcepcionDeDominio("La consulta indicada no existe.", Consulta.CodigoConsultaNoEncontrada);

        PoliticaAccesoConsultas.ExigirTitularOCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            consulta);

        return MapeoConsultas.MapearDetalle(consulta);
    }
}

public sealed class ResponderConsultaHandler : IRequestHandler<ResponderConsultaCommand, DetalleConsultaDto>
{
    private readonly IRepositorioConsultas _repositorio;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly INotificadorTiempoRealConsultas _notificador;
    private readonly IRelojNegocio _reloj;

    public ResponderConsultaHandler(
        IRepositorioConsultas repositorio,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        INotificadorTiempoRealConsultas notificador,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _unidadTrabajo = unidadTrabajo;
        _notificador = notificador;
        _reloj = reloj;
    }

    public async Task<DetalleConsultaDto> Handle(ResponderConsultaCommand request, CancellationToken ct)
    {
        PoliticaAccesoConsultas.ExigirAutenticado(request.Actor.UsuarioId);

        var consulta = await _repositorio.ObtenerPorIdAsync(request.ConsultaId, ct)
            ?? throw new ExcepcionDeDominio("La consulta indicada no existe.", Consulta.CodigoConsultaNoEncontrada);

        PoliticaAccesoConsultas.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            consulta.ProgramaId);

        if (request.VersionEsperada.HasValue && request.VersionEsperada.Value != consulta.Version)
        {
            throw new ExcepcionDeDominio(
                "La consulta fue modificada simultáneamente. Actualiza la conversación e intenta nuevamente.",
                Consulta.CodigoConcurrenciaConflicto);
        }

        var respuesta = consulta.Responder(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Texto,
            _reloj.AhoraUtc);

        await _unidadTrabajo.GuardarCambiosAsync(ct);

        await _notificador.NotificarRespuestaRegistradaAsync(
            new AvisoConsultaTiempoRealDto(
                "RespuestaRegistrada",
                consulta.Id,
                consulta.AutorUsuarioId,
                consulta.ProgramaId,
                consulta.Estado,
                consulta.Version,
                consulta.ActualizadaEnUtc,
                MapeoConsultas.MapearMensaje(respuesta)),
            ct);

        return MapeoConsultas.MapearDetalle(consulta);
    }
}

public sealed class CerrarConsultaHandler : IRequestHandler<CerrarConsultaCommand, DetalleConsultaDto>
{
    private readonly IRepositorioConsultas _repositorio;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly INotificadorTiempoRealConsultas _notificador;
    private readonly IRelojNegocio _reloj;

    public CerrarConsultaHandler(
        IRepositorioConsultas repositorio,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        INotificadorTiempoRealConsultas notificador,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _unidadTrabajo = unidadTrabajo;
        _notificador = notificador;
        _reloj = reloj;
    }

    public async Task<DetalleConsultaDto> Handle(CerrarConsultaCommand request, CancellationToken ct)
    {
        PoliticaAccesoConsultas.ExigirAutenticado(request.Actor.UsuarioId);

        var consulta = await _repositorio.ObtenerPorIdAsync(request.ConsultaId, ct)
            ?? throw new ExcepcionDeDominio("La consulta indicada no existe.", Consulta.CodigoConsultaNoEncontrada);

        PoliticaAccesoConsultas.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            consulta.ProgramaId);

        if (request.VersionEsperada.HasValue && request.VersionEsperada.Value != consulta.Version)
        {
            throw new ExcepcionDeDominio(
                "La consulta fue modificada simultáneamente. Actualiza la conversación e intenta nuevamente.",
                Consulta.CodigoConcurrenciaConflicto);
        }

        consulta.Cerrar(_reloj.AhoraUtc);

        await _unidadTrabajo.GuardarCambiosAsync(ct);

        await _notificador.NotificarConsultaCerradaAsync(
            new AvisoConsultaTiempoRealDto(
                "ConsultaCerrada",
                consulta.Id,
                consulta.AutorUsuarioId,
                consulta.ProgramaId,
                consulta.Estado,
                consulta.Version,
                consulta.ActualizadaEnUtc),
            ct);

        return MapeoConsultas.MapearDetalle(consulta);
    }
}
