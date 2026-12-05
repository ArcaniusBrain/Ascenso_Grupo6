using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;

/// <summary>Reporte registrado.</summary>
public sealed record ReporteRegistradoDto(
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    string Origen,
    bool Tardio,
    DateTimeOffset EntregadoUtc);

/// <summary>
/// El becario (HU-24.1) o el enlace de la universidad (HU-24.2) registran el reporte académico de una beca.
/// El origen lo decide el rol del actor, no el cuerpo de la petición (design.md §12).
/// </summary>
public sealed record RegistrarReporteAcademicoCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? CodigoPeriodo,
    decimal? Promedio,
    int? MateriasAprobadas,
    int? MateriasReprobadas,
    string? EstadoMatricula,
    Guid? CorrelationId = null) : IRequest<ReporteRegistradoDto>;

/// <summary>
/// Handler delgado (design.md §7): carga la referencia de la beca, autoriza, valida el periodo, lee el plazo,
/// invoca <see cref="ReporteAcademico.Registrar"/> y confirma en una transacción el reporte, el
/// <see cref="RegistroDecision"/> REPORTE_ACADEMICO, <c>DecisionRegistrada.v1</c> y <c>ReporteAcademicoRegistrado.v1</c>.
/// </summary>
public sealed class RegistrarReporteAcademicoHandler(
    IConsultaBecasSeguimiento becas,
    IConsultaPeriodosRegistrados periodos,
    IConsultaUniversidades universidades,
    IPlazoReporteRepository plazos,
    IReporteAcademicoRepository reportes,
    IUnidadTrabajoSeguimiento unidadTrabajo,
    ClasificadorEstadoMatricula clasificador,
    IRelojNegocio reloj) : IRequestHandler<RegistrarReporteAcademicoCommand, ReporteRegistradoDto>
{
    public const string NombreEventoIntegracion = "ReporteAcademicoRegistrado.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ReporteRegistradoDto> Handle(RegistrarReporteAcademicoCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ValidarAutenticado(request.Actor);
        var actor = request.Actor!;

        var beca = await becas.ObtenerAsync(request.BecaId, cancellationToken)
            ?? throw PoliticaAutorizacionSeguimiento.BecaNoEncontrada();
        var origen = PoliticaAutorizacionSeguimiento.ResolverOrigenRegistro(actor, beca);

        Guid? universidadOrigenId = null;
        if (origen == OrigenReporte.ENLACE_UNIVERSIDAD)
        {
            universidadOrigenId = actor.UniversidadId;
            _ = await universidades.ObtenerAsync(universidadOrigenId!.Value, cancellationToken)
                ?? throw new ExcepcionDeDominio(
                    "La universidad del enlace no está registrada como universidad aliada.",
                    "UNIVERSIDAD_NO_REGISTRADA");
        }

        if (string.IsNullOrWhiteSpace(request.CodigoPeriodo))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.PeriodoNoRegistrado, "PERIODO_NO_REGISTRADO");
        }

        var periodo = new CodigoPeriodo(request.CodigoPeriodo);
        await ConsultasComunes.ExigirPeriodoRegistradoAsync(periodos, periodo, cancellationToken);

        var plazo = await plazos.ObtenerPorProgramaYPeriodoAsync(beca.ProgramaId, periodo, cancellationToken);
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = ConsultasComunes.ResolverCorrelationId(request.CorrelationId);

        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(),
            beca.BecaId,
            periodo,
            request.Promedio,
            request.MateriasAprobadas,
            request.MateriasReprobadas,
            request.EstadoMatricula,
            origen,
            universidadOrigenId,
            actor.UsuarioId,
            plazo,
            ahoraUtc,
            clasificador);

        var registro = RegistroDecision.Crear(
            TipoDecision.REPORTE_ACADEMICO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.BecaId),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            $"Reporte académico del periodo {periodo.Valor} registrado ({origen}).",
            ConsultasComunes.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PropietarioUsuarioId,
            datosJson: JsonSerializer.Serialize(
                new
                {
                    reporteId = reporte.Id,
                    codigoPeriodo = periodo.Valor,
                    origen = origen.ToString(),
                    tardio = reporte.Tardio
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: reporte.Id,
            Payload: new ReporteAcademicoRegistradoV1(
                reporte.Id,
                beca.BecaId,
                periodo.Valor,
                reporte.Promedio.Valor,
                reporte.MateriasAprobadas,
                reporte.MateriasReprobadas,
                reporte.Matricula.TextoOriginal,
                reporte.Matricula.Clasificacion.ToString(),
                origen.ToString(),
                reporte.Tardio),
            correlationId,
            ahoraUtc);

        await reportes.AgregarAsync(reporte, cancellationToken);
        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        reporte.LimpiarEventos();

        return new ReporteRegistradoDto(
            reporte.Id,
            reporte.BecaId,
            reporte.Periodo.Valor,
            reporte.Origen.ToString(),
            reporte.Tardio,
            reporte.EntregadoUtc);
    }
}
