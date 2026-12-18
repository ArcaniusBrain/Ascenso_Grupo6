using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.EvaluacionesCumplimiento;

/// <summary>Reporte pendiente de evaluación mostrado al coordinador (HU-25.1 paso 4).</summary>
public sealed record ReportePendienteEvaluacionDto(
    Guid ReporteId,
    Guid BecaId,
    Guid ProgramaId,
    string CodigoPeriodo,
    string NombreBecario,
    string Origen,
    bool Tardio,
    DateTimeOffset EntregadoUtc);

/// <summary>Lista de pendientes; <c>Mensaje</c> solo viene cuando la lista está vacía (HU-25.1 E6).</summary>
public sealed record PendientesEvaluacionDto(IReadOnlyList<ReportePendienteEvaluacionDto> Items, string? Mensaje);

/// <summary>Resultado de una condición evaluada.</summary>
public sealed record ResultadoCondicionDto(string Condicion, bool Cumple);

/// <summary>Evaluación de cumplimiento registrada (HU-25.1 E3, E4).</summary>
public sealed record EvaluacionCumplimientoDto(
    Guid EvaluacionId,
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    string Resultado,
    IReadOnlyList<ResultadoCondicionDto> Resultados,
    IReadOnlyList<string> CondicionesIncumplidas,
    Guid EvaluadorId,
    DateTimeOffset EvaluadoUtc);

/// <summary>
/// Reporte junto a las condiciones de permanencia vigentes del programa (HU-25.1 paso 5). Si S5 no conoce las
/// condiciones del programa, <c>Condiciones</c> va vacía y <c>MensajeSinCondiciones</c> trae el literal (design.md §6).
/// </summary>
public sealed record ReporteParaEvaluarDto(
    ReporteAcademicoDto Reporte,
    Guid ProgramaId,
    IReadOnlyList<string> Condiciones,
    string? MensajeSinCondiciones,
    EvaluacionCumplimientoDto? Evaluacion);

/// <summary>
/// Reportes sin evaluar de los programas del coordinador, de cualquier origen (HU-25.1 E6, E10, E11; design.md §4).
/// </summary>
public sealed record ListarPendientesEvaluacionQuery(ActorActual? Actor, Guid? ProgramaId, string? CodigoPeriodo)
    : IRequest<PendientesEvaluacionDto>;

public sealed class ListarPendientesEvaluacionHandler(IConsultaEvaluacionesSeguimiento consulta, IConsultaPersonas personas)
    : IRequestHandler<ListarPendientesEvaluacionQuery, PendientesEvaluacionDto>
{
    public async Task<PendientesEvaluacionDto> Handle(ListarPendientesEvaluacionQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ExigirRol(request.Actor, PoliticaAutorizacionSeguimiento.RolCoordinador);

        IReadOnlyCollection<Guid> programas;
        if (request.ProgramaId is { } programaId && programaId != Guid.Empty)
        {
            PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma(request.Actor, programaId);
            programas = [programaId];
        }
        else
        {
            programas = request.Actor!.ProgramasAsignados ?? [];
        }

        if (programas.Count == 0)
        {
            return new PendientesEvaluacionDto([], MensajesSeguimiento.SinReportesPendientes);
        }

        var periodo = string.IsNullOrWhiteSpace(request.CodigoPeriodo) ? null : new CodigoPeriodo(request.CodigoPeriodo).Valor;
        var pendientes = await consulta.ListarPendientesAsync(programas, periodo, cancellationToken);
        if (pendientes.Count == 0)
        {
            return new PendientesEvaluacionDto([], MensajesSeguimiento.SinReportesPendientes);
        }

        var nombres = await personas.ObtenerNombresAsync(
            pendientes.Select(p => p.PostulanteId).Distinct().ToList(),
            cancellationToken);

        var items = pendientes
            .OrderBy(p => p.EntregadoUtc)
            .Select(p => new ReportePendienteEvaluacionDto(
                p.ReporteId,
                p.BecaId,
                p.ProgramaId,
                p.CodigoPeriodo,
                nombres.TryGetValue(p.PostulanteId, out var nombre) ? nombre : ListarAlertasEntregaTardiaHandler.NombreDesconocido,
                p.Origen.ToString(),
                p.Tardio,
                p.EntregadoUtc))
            .ToList();

        return new PendientesEvaluacionDto(items, null);
    }
}

/// <summary>
/// Reporte para evaluar con las condiciones vigentes del programa (HU-25.1 paso 5). Solo el coordinador del
/// programa de la beca; para cualquier otro actor el reporte no existe (HU-25.1 E10, design.md §5).
/// </summary>
public sealed record ConsultarReporteParaEvaluarQuery(ActorActual? Actor, Guid ReporteId) : IRequest<ReporteParaEvaluarDto>;

public sealed class ConsultarReporteParaEvaluarHandler(
    IReporteAcademicoRepository reportes,
    IConsultaBecasSeguimiento becas,
    IConsultaCondicionesPrograma condiciones,
    IEvaluacionCumplimientoRepository evaluaciones,
    IConsultaUniversidades universidades)
    : IRequestHandler<ConsultarReporteParaEvaluarQuery, ReporteParaEvaluarDto>
{
    public async Task<ReporteParaEvaluarDto> Handle(ConsultarReporteParaEvaluarQuery request, CancellationToken cancellationToken)
    {
        var (reporte, beca) = await AccesoEvaluacion.CargarReporteDelCoordinadorAsync(
            request.Actor, request.ReporteId, reportes, becas, cancellationToken);

        var condicionesPrograma = await condiciones.ObtenerAsync(beca.ProgramaId, cancellationToken);
        var evaluacion = await evaluaciones.ObtenerPorReporteAsync(reporte.Id, cancellationToken);

        var nombresUniversidad = reporte.UniversidadOrigenId is { } universidadId
            ? await universidades.ObtenerNombresAsync([universidadId], cancellationToken)
            : new Dictionary<Guid, string>();

        return new ReporteParaEvaluarDto(
            AccesoEvaluacion.MapearReporte(reporte, nombresUniversidad),
            beca.ProgramaId,
            condicionesPrograma?.Enumerar() ?? [],
            condicionesPrograma is null ? MensajesSeguimiento.ProgramaSinCondiciones : null,
            evaluacion is null ? null : AccesoEvaluacion.MapearEvaluacion(evaluacion));
    }
}

/// <summary>
/// El coordinador del programa registra la evaluación del reporte (HU-25.1 pasos 6–8). Handler delgado
/// (design.md §8): autoriza, comprueba que no exista otra evaluación, lee las condiciones, invoca el dominio y
/// confirma en una transacción la evaluación, el <see cref="RegistroDecision"/> CUMPLIMIENTO_EVALUADO,
/// <c>DecisionRegistrada.v1</c>, <c>CumplimientoEvaluado.v1</c> (siempre, RF-26) y, si no cumple, <c>IncumplimientoDetectado.v1</c>. No cambia el estado de la beca.
/// </summary>
public sealed record RegistrarEvaluacionCumplimientoCommand(
    ActorActual? Actor,
    Guid ReporteId,
    IReadOnlyCollection<MarcaCondicion>? Resultados,
    Guid? CorrelationId = null) : IRequest<EvaluacionCumplimientoDto>;

public sealed class RegistrarEvaluacionCumplimientoHandler(
    IReporteAcademicoRepository reportes,
    IConsultaBecasSeguimiento becas,
    IConsultaCondicionesPrograma condiciones,
    IEvaluacionCumplimientoRepository evaluaciones,
    IUnidadTrabajoSeguimiento unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<RegistrarEvaluacionCumplimientoCommand, EvaluacionCumplimientoDto>
{
    public const string NombreEventoIncumplimiento = "IncumplimientoDetectado.v1";
    public const string NombreEventoCumplimientoEvaluado = "CumplimientoEvaluado.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<EvaluacionCumplimientoDto> Handle(
        RegistrarEvaluacionCumplimientoCommand request,
        CancellationToken cancellationToken)
    {
        var (reporte, beca) = await AccesoEvaluacion.CargarReporteDelCoordinadorAsync(
            request.Actor, request.ReporteId, reportes, becas, cancellationToken);
        var actor = request.Actor!;

        if (await evaluaciones.ExisteParaReporteAsync(reporte.Id, cancellationToken))
        {
            throw new ExcepcionEvaluacionDuplicada();
        }

        var condicionesPrograma = await condiciones.ObtenerAsync(beca.ProgramaId, cancellationToken);
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = ConsultasComunes.ResolverCorrelationId(request.CorrelationId);

        var evaluacion = EvaluacionCumplimiento.Evaluar(
            Guid.NewGuid(),
            reporte,
            beca.ProgramaId,
            condicionesPrograma,
            request.Resultados,
            actor.UsuarioId,
            ahoraUtc);

        var incumplidas = evaluacion.CondicionesIncumplidas;
        var resultadoTexto = evaluacion.Resultado == ResultadoGlobal.CUMPLE ? "Cumple" : "No cumple";

        var registro = RegistroDecision.Crear(
            TipoDecision.CUMPLIMIENTO_EVALUADO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.BecaId),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            $"Evaluación de permanencia del periodo {evaluacion.Periodo.Valor}: {resultadoTexto}.",
            ConsultasComunes.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PropietarioUsuarioId,
            datosJson: JsonSerializer.Serialize(
                new
                {
                    evaluacionId = evaluacion.Id,
                    reporteId = reporte.Id,
                    codigoPeriodo = evaluacion.Periodo.Valor,
                    resultado = evaluacion.Resultado.ToString(),
                    condicionesIncumplidas = incumplidas
                },
                JsonOptions));

        // RF-26 / HU-26.2: toda evaluación, favorable o no, para que S4 conozca la última de cada beca.
        var eventos = new List<EventoIntegracionSaliente>
        {
            new(
                NombreEventoCumplimientoEvaluado,
                SchemaVersion: 1,
                AggregateId: evaluacion.Id,
                Payload: new CumplimientoEvaluadoV1(
                    evaluacion.Id,
                    reporte.Id,
                    beca.BecaId,
                    evaluacion.Periodo.Valor,
                    evaluacion.Resultado.ToString(),
                    evaluacion.EvaluadoUtc),
                correlationId,
                ahoraUtc)
        };

        if (evaluacion.Resultado == ResultadoGlobal.NO_CUMPLE)
        {
            eventos.Add(new EventoIntegracionSaliente(
                NombreEventoIncumplimiento,
                SchemaVersion: 1,
                AggregateId: evaluacion.Id,
                Payload: new IncumplimientoDetectadoV1(
                    evaluacion.Id,
                    reporte.Id,
                    beca.BecaId,
                    evaluacion.Periodo.Valor,
                    incumplidas),
                correlationId,
                ahoraUtc));
        }

        await evaluaciones.AgregarAsync(evaluacion, cancellationToken);
        await unidadTrabajo.ConfirmarDecisionAsync(registro, eventos, cancellationToken);
        evaluacion.LimpiarEventos();

        return AccesoEvaluacion.MapearEvaluacion(evaluacion);
    }
}

/// <summary>Carga y autorización comunes de la evaluación, y mapeos a DTO.</summary>
internal static class AccesoEvaluacion
{
    /// <summary>
    /// Devuelve el reporte y su beca solo si el actor es coordinador del programa de la beca. En cualquier otro caso
    /// el reporte se trata como inexistente, para no revelar reportes de programas ajenos (HU-25.1 FA-4, E10).
    /// </summary>
    public static async Task<(ReporteAcademico Reporte, ReferenciaBeca Beca)> CargarReporteDelCoordinadorAsync(
        ActorActual? actor,
        Guid reporteId,
        IReporteAcademicoRepository reportes,
        IConsultaBecasSeguimiento becas,
        CancellationToken ct)
    {
        PoliticaAutorizacionSeguimiento.ValidarAutenticado(actor);

        var reporte = await reportes.ObtenerPorIdAsync(reporteId, ct) ?? throw ReporteNoEncontrado();
        var beca = await becas.ObtenerAsync(reporte.BecaId, ct) ?? throw ReporteNoEncontrado();

        if (!PoliticaAutorizacionSeguimiento.EsCoordinadorDePrograma(actor, beca.ProgramaId))
        {
            throw ReporteNoEncontrado();
        }

        return (reporte, beca);
    }

    public static ExcepcionDeDominio ReporteNoEncontrado() =>
        new(MensajesSeguimiento.ReporteNoEncontrado, "REPORTE_NO_ENCONTRADO");

    public static EvaluacionCumplimientoDto MapearEvaluacion(EvaluacionCumplimiento evaluacion) =>
        new(
            evaluacion.Id,
            evaluacion.ReporteId,
            evaluacion.BecaId,
            evaluacion.Periodo.Valor,
            evaluacion.Resultado.ToString(),
            evaluacion.Resultados.Select(r => new ResultadoCondicionDto(r.Condicion, r.Cumple)).ToList(),
            evaluacion.CondicionesIncumplidas,
            evaluacion.EvaluadorId,
            evaluacion.EvaluadoUtc);

    public static ReporteAcademicoDto MapearReporte(ReporteAcademico r, IReadOnlyDictionary<Guid, string> nombresUniversidad) =>
        new(
            r.Id,
            r.BecaId,
            r.Periodo.Valor,
            r.Promedio.Valor,
            r.MateriasAprobadas,
            r.MateriasReprobadas,
            r.Matricula.TextoOriginal,
            r.Matricula.Clasificacion.ToString(),
            r.Origen.ToString(),
            r.UniversidadOrigenId is { } u && nombresUniversidad.TryGetValue(u, out var nombre)
                ? nombre
                : r.Origen == OrigenReporte.BECARIO ? ListarReportesBecaHandler.DescripcionOrigenBecario : r.Origen.ToString(),
            r.AutorId,
            r.EntregadoUtc,
            r.Tardio);
}
