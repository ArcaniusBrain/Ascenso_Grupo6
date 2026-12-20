using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;

/// <summary>Quién entrega el reporte, por qué vía y en qué momento.</summary>
internal sealed record EntregaReporte(
    OrigenReporte Origen,
    Guid? UniversidadOrigenId,
    Guid AutorId,
    string Rol,
    DateTimeOffset EntregadoUtc,
    Guid CorrelationId);

/// <summary>
/// Reporte con su decisión y su evento, listos para confirmarse en una transacción. Lo comparten las tres vías de
/// entrada (HU-24.1, HU-24.2 y HU-24.3), para que dejen el mismo rastro.
/// </summary>
internal sealed record RegistroReporte(ReporteAcademico Reporte, RegistroDecision Decision, EventoIntegracionSaliente Evento)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static RegistroReporte Crear(
        ReferenciaBeca beca,
        CodigoPeriodo periodo,
        decimal? promedio,
        int? materiasAprobadas,
        int? materiasReprobadas,
        string? estadoMatricula,
        PlazoReporte? plazo,
        EntregaReporte entrega,
        ClasificadorEstadoMatricula clasificador)
    {
        var reporte = ReporteAcademico.Registrar(
            Guid.NewGuid(),
            beca.BecaId,
            periodo,
            promedio,
            materiasAprobadas,
            materiasReprobadas,
            estadoMatricula,
            entrega.Origen,
            entrega.UniversidadOrigenId,
            entrega.AutorId,
            plazo,
            entrega.EntregadoUtc,
            clasificador);

        var decision = RegistroDecision.Crear(
            TipoDecision.REPORTE_ACADEMICO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.BecaId),
            ActorDecision.Usuario(entrega.AutorId, entrega.Rol),
            entrega.EntregadoUtc,
            $"Reporte académico del periodo {periodo.Valor} registrado ({entrega.Origen}).",
            ConsultasComunes.ServicioOrigen,
            entrega.CorrelationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PropietarioUsuarioId,
            datosJson: JsonSerializer.Serialize(
                new
                {
                    reporteId = reporte.Id,
                    codigoPeriodo = periodo.Valor,
                    origen = entrega.Origen.ToString(),
                    tardio = reporte.Tardio
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            RegistrarReporteAcademicoHandler.NombreEventoIntegracion,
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
                entrega.Origen.ToString(),
                reporte.Tardio),
            entrega.CorrelationId,
            entrega.EntregadoUtc);

        return new RegistroReporte(reporte, decision, evento);
    }
}
