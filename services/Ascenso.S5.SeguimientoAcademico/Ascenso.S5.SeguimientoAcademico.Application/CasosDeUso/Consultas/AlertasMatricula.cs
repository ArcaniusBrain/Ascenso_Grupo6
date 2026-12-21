using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;

/// <summary>Alerta de un estado de matrícula que el sistema no pudo clasificar (ADR-29 §4).</summary>
public sealed record AlertaMatriculaNoReconocidaDto(
    Guid ReporteId,
    Guid BecaId,
    Guid ProgramaId,
    string CodigoPeriodo,
    string NombreBecario,
    string EstadoMatricula,
    DateTimeOffset EntregadoUtc,
    string Mensaje);

/// <summary>
/// Reportes por API con matrícula no reconocida (HU-24.3): el coordinador ve los de sus programas y el enlace, los de su
/// universidad. Ambos pueden filtrar por programa; el coordinador solo por uno que coordina (mostrar-reportes-academicos
/// D9). Solo informa: no cambia el reporte ni aplica consecuencias.
/// </summary>
public sealed record ListarAlertasMatriculaQuery(ActorActual? Actor, string? CodigoPeriodo, Guid? ProgramaId = null)
    : IRequest<IReadOnlyList<AlertaMatriculaNoReconocidaDto>>;

public sealed class ListarAlertasMatriculaHandler(IConsultaReportesSeguimiento consultaReportes, IConsultaPersonas personas)
    : IRequestHandler<ListarAlertasMatriculaQuery, IReadOnlyList<AlertaMatriculaNoReconocidaDto>>
{
    public async Task<IReadOnlyList<AlertaMatriculaNoReconocidaDto>> Handle(
        ListarAlertasMatriculaQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? programas = null;
        Guid? universidadId = null;
        var programaFiltro = request.ProgramaId is { } pedido && pedido != Guid.Empty ? pedido : (Guid?)null;
        if (PoliticaAutorizacionSeguimiento.TieneRol(request.Actor, PoliticaAutorizacionSeguimiento.RolEnlaceUniversidad))
        {
            universidadId = PoliticaAutorizacionSeguimiento.ExigirUniversidadDelEnlace(request.Actor);
        }
        else
        {
            PoliticaAutorizacionSeguimiento.ExigirRol(request.Actor, PoliticaAutorizacionSeguimiento.RolCoordinador);
            if (programaFiltro is { } programaId)
            {
                PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma(request.Actor, programaId);
            }

            programas = request.Actor!.ProgramasAsignados ?? [];
        }

        var periodo = string.IsNullOrWhiteSpace(request.CodigoPeriodo) ? null : request.CodigoPeriodo;
        var sinReconocer = await consultaReportes.ListarMatriculaNoReconocidaAsync(
            programas, universidadId, programaFiltro, periodo, cancellationToken);
        var nombres = await personas.ObtenerNombresAsync(
            sinReconocer.Select(r => r.PostulanteId).Distinct().ToList(),
            cancellationToken);

        return sinReconocer
            .OrderByDescending(r => r.EntregadoUtc)
            .Select(r =>
            {
                var nombre = nombres.TryGetValue(r.PostulanteId, out var conocido)
                    ? conocido
                    : ListarAlertasEntregaTardiaHandler.NombreDesconocido;
                return new AlertaMatriculaNoReconocidaDto(
                    r.ReporteId,
                    r.BecaId,
                    r.ProgramaId,
                    r.CodigoPeriodo,
                    nombre,
                    r.EstadoMatricula,
                    r.EntregadoUtc,
                    MensajesSeguimiento.AlertaMatriculaNoReconocida(nombre, r.CodigoPeriodo, r.EstadoMatricula));
            })
            .ToList();
    }
}
