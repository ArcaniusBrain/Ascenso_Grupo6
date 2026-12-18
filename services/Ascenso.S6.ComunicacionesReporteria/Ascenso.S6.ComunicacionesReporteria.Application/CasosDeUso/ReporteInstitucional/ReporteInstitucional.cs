using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;

/// <summary>Respuesta pública de una solicitud del reporte consolidado institucional (HU-34.1).</summary>
public sealed record ReporteInstitucionalDto(
    Guid SolicitudId,
    string Estado,
    string? Mensaje,
    string Desglose,
    string? ValorDesglose,
    DateTimeOffset SolicitadoEnUtc,
    DateTimeOffset? CompletadoEnUtc,
    CifrasConsolidado? Cifras)
{
    public static ReporteInstitucionalDto Desde(SolicitudReporteInstitucional s) => new(
        s.Id,
        s.Estado.ToString(),
        s.Estado switch
        {
            EstadoSolicitudInstitucional.PREPARANDO => MensajesConsolidado.ReportePreparando,
            EstadoSolicitudInstitucional.LISTO => s.Cifras?.MensajeSinDatos,
            _ => s.MensajeEstado
        },
        s.TipoDesglose.ToString(),
        s.ValorDesglose,
        s.SolicitadoEnUtc,
        s.CompletadoEnUtc,
        s.Estado == EstadoSolicitudInstitucional.LISTO ? s.Cifras : null);
}

// ── Solicitar (HU-34.1 pasos 1 a 3 y 5 a 6, FA-1, FA-2, FA-4) ──

public sealed record SolicitarReporteInstitucionalCommand(
    ActorSolicitudComunicaciones Actor,
    TipoDesglose Desglose,
    string? Valor) : IRequest<ReporteInstitucionalDto>;

public sealed class SolicitarReporteInstitucionalHandler
    : IRequestHandler<SolicitarReporteInstitucionalCommand, ReporteInstitucionalDto>
{
    private readonly IProyeccionConsolidadoInstitucional _proyeccion;
    private readonly IRepositorioSolicitudesInstitucionales _solicitudes;
    private readonly IColaReportesInstitucionales _cola;
    private readonly IRelojNegocio _reloj;

    public SolicitarReporteInstitucionalHandler(
        IProyeccionConsolidadoInstitucional proyeccion,
        IRepositorioSolicitudesInstitucionales solicitudes,
        IColaReportesInstitucionales cola,
        IRelojNegocio reloj)
    {
        _proyeccion = proyeccion;
        _solicitudes = solicitudes;
        _cola = cola;
        _reloj = reloj;
    }

    public async Task<ReporteInstitucionalDto> Handle(SolicitarReporteInstitucionalCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionInstitucional.ExigirDireccion(request.Actor);

        var criterio = CriterioDesglose.Crear(request.Desglose, request.Valor);
        if (criterio.Tipo == TipoDesglose.PERIODO
            && !await _proyeccion.ExistePeriodoAsync(criterio.Valor!, cancellationToken))
        {
            throw new ExcepcionDeDominio(MensajesConsolidado.PeriodoInexistente(criterio.Valor!), "PERIODO_INEXISTENTE");
        }

        var solicitud = new SolicitudReporteInstitucional(
            Guid.NewGuid(),
            criterio.Tipo,
            criterio.Valor,
            request.Actor.UsuarioId,
            EstadoSolicitudInstitucional.PREPARANDO,
            MensajesConsolidado.ReportePreparando,
            _reloj.AhoraUtc,
            CompletadoEnUtc: null,
            Cifras: null);

        await _solicitudes.GuardarAsync(solicitud, cancellationToken);
        await _cola.EncolarAsync(solicitud.Id, cancellationToken);

        return ReporteInstitucionalDto.Desde(solicitud);
    }
}

// ── Generar en segundo plano (HU-34.1 pasos 3, 4 y 7) ──

public sealed record GenerarReporteInstitucionalCommand(Guid SolicitudId) : IRequest;

public sealed class GenerarReporteInstitucionalHandler : IRequestHandler<GenerarReporteInstitucionalCommand>
{
    public const string MensajeFallo = "No se pudo preparar el reporte. Intenta generarlo nuevamente.";

    private readonly IProyeccionConsolidadoInstitucional _proyeccion;
    private readonly IRepositorioSolicitudesInstitucionales _solicitudes;
    private readonly PoliticaConteoConsolidado _politica;
    private readonly IRelojNegocio _reloj;

    public GenerarReporteInstitucionalHandler(
        IProyeccionConsolidadoInstitucional proyeccion,
        IRepositorioSolicitudesInstitucionales solicitudes,
        PoliticaConteoConsolidado politica,
        IRelojNegocio reloj)
    {
        _proyeccion = proyeccion;
        _solicitudes = solicitudes;
        _politica = politica;
        _reloj = reloj;
    }

    public async Task Handle(GenerarReporteInstitucionalCommand request, CancellationToken cancellationToken)
    {
        var solicitud = await _solicitudes.ObtenerAsync(request.SolicitudId, cancellationToken);
        if (solicitud is null || solicitud.Estado != EstadoSolicitudInstitucional.PREPARANDO)
        {
            return;
        }

        SolicitudReporteInstitucional actualizada;
        try
        {
            var criterio = CriterioDesglose.Crear(solicitud.TipoDesglose, solicitud.ValorDesglose);
            var datos = await _proyeccion.CargarHechosAsync(criterio, cancellationToken);
            var resultado = CalculadoraConsolidadoInstitucional.Calcular(datos, criterio, _politica);
            var ahora = _reloj.AhoraUtc;

            actualizada = solicitud with
            {
                Estado = EstadoSolicitudInstitucional.LISTO,
                MensajeEstado = null,
                CompletadoEnUtc = ahora,
                Cifras = new CifrasConsolidado(
                    resultado.TotalPostulantes,
                    resultado.BecariosActivos,
                    resultado.PresupuestoGestionado,
                    resultado.PresupuestoDesembolsado,
                    resultado.MensajeSinDatos,
                    resultado.MotivoSinDesgloseMonetario,
                    ahora)
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            actualizada = solicitud with
            {
                Estado = EstadoSolicitudInstitucional.FALLIDO,
                MensajeEstado = MensajeFallo,
                CompletadoEnUtc = _reloj.AhoraUtc
            };
        }

        await _solicitudes.GuardarAsync(actualizada, cancellationToken);
    }
}

// ── Consultar (HU-34.1 paso 7, FA-2, FA-5) ──

public sealed record ObtenerReporteInstitucionalQuery(
    ActorSolicitudComunicaciones Actor,
    Guid SolicitudId) : IRequest<ReporteInstitucionalDto>;

public sealed class ObtenerReporteInstitucionalHandler
    : IRequestHandler<ObtenerReporteInstitucionalQuery, ReporteInstitucionalDto>
{
    private readonly IConsultaInstitucional _consulta;

    public ObtenerReporteInstitucionalHandler(IConsultaInstitucional consulta) => _consulta = consulta;

    public async Task<ReporteInstitucionalDto> Handle(ObtenerReporteInstitucionalQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionInstitucional.ExigirDireccion(request.Actor);

        var solicitud = await _consulta.ObtenerAsync(request.SolicitudId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El reporte solicitado no existe.", "REPORTE_NO_ENCONTRADO");

        return ReporteInstitucionalDto.Desde(solicitud);
    }
}
