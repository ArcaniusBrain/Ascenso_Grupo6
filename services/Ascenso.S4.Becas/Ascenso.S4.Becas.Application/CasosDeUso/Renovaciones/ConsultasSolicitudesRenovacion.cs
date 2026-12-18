using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>Última evaluación de cumplimiento mostrada al coordinador (HU-26.2 paso 2).</summary>
public sealed record UltimaEvaluacionDto(string Resultado, string CodigoPeriodo, DateTimeOffset EvaluadoUtc);

/// <summary>Detalle de una solicitud de renovación para el coordinador (HU-26.2 pasos 1–2).</summary>
public sealed record SolicitudRenovacionDetalleDto(
    SolicitudRenovacionDto Solicitud,
    string EstadoBeca,
    UltimaEvaluacionDto? UltimaEvaluacion,
    string? JustificacionResolucion,
    DateTimeOffset? ResueltaUtc);

/// <summary>Lista de solicitudes de renovación del coordinador (HU-26.2 paso 1).</summary>
public sealed record ListaSolicitudesRenovacionDto(IReadOnlyList<SolicitudRenovacionResumenDto> Items);

/// <summary>
/// Solicitudes de renovación de los programas del coordinador. Por defecto solo las pendientes; con
/// <c>ProgramaId</c> el programa debe estar asignado (HU-26.2 FA-8, RF-37).
/// </summary>
public sealed record ListarSolicitudesRenovacionQuery(
    ActorActual? Actor,
    Guid? ProgramaId,
    string? Estado) : IRequest<ListaSolicitudesRenovacionDto>;

public sealed class ListarSolicitudesRenovacionHandler(IConsultaSolicitudesRenovacion consulta)
    : IRequestHandler<ListarSolicitudesRenovacionQuery, ListaSolicitudesRenovacionDto>
{
    public async Task<ListaSolicitudesRenovacionDto> Handle(ListarSolicitudesRenovacionQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var actor = request.Actor!;

        if (!string.Equals(actor.Rol?.Trim(), PoliticaAutorizacionGestionBeca.RolCoordinador, StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaNoAsignado, "PROGRAMA_NO_ASIGNADO");
        }

        IReadOnlyCollection<Guid> programas;
        if (request.ProgramaId is { } programaId && programaId != Guid.Empty)
        {
            RenovacionesComun.ExigirCoordinadorDelPrograma(actor, programaId);
            programas = [programaId];
        }
        else
        {
            programas = actor.ProgramasAsignados ?? [];
        }

        if (programas.Count == 0)
        {
            return new ListaSolicitudesRenovacionDto([]);
        }

        var items = await consulta.ListarAsync(programas, InterpretarEstado(request.Estado), cancellationToken);
        return new ListaSolicitudesRenovacionDto(items);
    }

    /// <summary>Sin estado: pendientes. "TODAS" devuelve todas; un estado desconocido se rechaza.</summary>
    private static EstadoSolicitudRenovacion? InterpretarEstado(string? estado) =>
        (estado ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "" or "PENDIENTE" => EstadoSolicitudRenovacion.Pendiente,
            "APROBADA" => EstadoSolicitudRenovacion.Aprobada,
            "RECHAZADA" => EstadoSolicitudRenovacion.Rechazada,
            "TODAS" => null,
            _ => throw new ExcepcionDeDominio(
                "El estado debe ser PENDIENTE, APROBADA, RECHAZADA o TODAS.",
                "ESTADO_SOLICITUD_INVALIDO")
        };
}

/// <summary>Una solicitud con la última evaluación de cumplimiento del becario (HU-26.2 pasos 1–2).</summary>
public sealed record ConsultarSolicitudRenovacionQuery(
    ActorActual? Actor,
    Guid BecaId,
    Guid SolicitudId) : IRequest<SolicitudRenovacionDetalleDto>;

public sealed class ConsultarSolicitudRenovacionHandler(
    IBecaRepository becas,
    IConsultaCumplimientoBeca cumplimiento) : IRequestHandler<ConsultarSolicitudRenovacionQuery, SolicitudRenovacionDetalleDto>
{
    public async Task<SolicitudRenovacionDetalleDto> Handle(ConsultarSolicitudRenovacionQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);

        var beca = await becas.ObtenerPorIdAsync(request.BecaId, cancellationToken);

        // Un coordinador de otro programa no ve la solicitud: se trata como inexistente (design.md §7).
        if (beca is null || !PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(request.Actor, beca.ProgramaId))
        {
            throw RenovacionesComun.BecaNoEncontrada();
        }

        var solicitud = beca.SolicitudesRenovacion.SingleOrDefault(s => s.Id == request.SolicitudId)
            ?? throw new ExcepcionDeDominio(MensajesBeca.SolicitudRenovacionNoEncontrada, "SOLICITUD_RENOVACION_NO_ENCONTRADA");

        var evaluacion = await cumplimiento.ObtenerUltimaAsync(beca.Id, cancellationToken);

        return new SolicitudRenovacionDetalleDto(
            RenovacionesComun.ADto(beca.Id, solicitud),
            beca.Estado.ToString(),
            evaluacion is null
                ? null
                : new UltimaEvaluacionDto(NombreResultado(evaluacion.Resultado), evaluacion.CodigoPeriodo, evaluacion.EvaluadoUtc),
            solicitud.JustificacionResolucion,
            solicitud.ResueltaUtc);
    }

    public static string NombreResultado(ResultadoCumplimiento resultado) =>
        resultado == ResultadoCumplimiento.Cumple ? "CUMPLE" : "NO_CUMPLE";
}
