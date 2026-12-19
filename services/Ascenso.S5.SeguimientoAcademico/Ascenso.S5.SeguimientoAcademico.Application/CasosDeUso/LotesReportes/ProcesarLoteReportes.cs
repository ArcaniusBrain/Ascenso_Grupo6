using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;

/// <summary>Procesa un envío ya aceptado. Lo invoca el consumidor de <c>LoteAcademicoRecibido.v1</c>.</summary>
public sealed record ProcesarLoteReportesCommand(Guid UniversidadId, Guid LoteId) : IRequest;

/// <summary>
/// Registra cada reporte del envío por separado (HU-24.3 FA-3): una transacción por reporte, con su decisión, su evento
/// y el resultado de su fila. Si se interrumpe, continúa con las filas pendientes sin duplicar (design.md §3).
/// </summary>
public sealed class ProcesarLoteReportesHandler(
    IAlmacenLotes lotes,
    ICodigosEstudiante codigos,
    IConsultaBecasSeguimiento becas,
    IConsultaPeriodosRegistrados periodos,
    IPlazoReporteRepository plazos,
    IReporteAcademicoRepository reportes,
    IUnidadTrabajoSeguimiento unidadTrabajo,
    ClasificadorEstadoMatricula clasificador) : IRequestHandler<ProcesarLoteReportesCommand>
{
    public const int TamanoPagina = 100;

    public async Task Handle(ProcesarLoteReportesCommand request, CancellationToken cancellationToken)
    {
        var lote = await lotes.ObtenerAsync(request.UniversidadId, request.LoteId, cancellationToken);
        if (lote is null || lote.Estado == EstadoLote.PROCESADO)
        {
            return;
        }

        lote.IniciarProceso();
        await unidadTrabajo.ConfirmarAsync([], cancellationToken);

        var envio = new Envio(
            lote.UniversidadId,
            lote.LoteId,
            new CodigoPeriodo(lote.CodigoPeriodo),
            new EntregaReporte(
                OrigenReporte.API_UNIVERSIDAD,
                lote.UniversidadId,
                lote.EmisorId,
                EmisorUniversidad.Rol,
                lote.RecibidoUtc,
                lote.LoteId),
            await periodos.EstaRegistradoAsync(lote.CodigoPeriodo, cancellationToken));

        while (true)
        {
            var pagina = await lotes.ListarPendientesAsync(envio.UniversidadId, envio.LoteId, TamanoPagina, cancellationToken);
            foreach (var numero in pagina)
            {
                await ProcesarFilaAsync(envio, numero, cancellationToken);
            }

            if (pagina.Count < TamanoPagina)
            {
                break;
            }
        }

        // Se vuelve a leer: un choque con otro proceso descarta lo que la sesión tenía cargado.
        lote = await lotes.ObtenerAsync(envio.UniversidadId, envio.LoteId, cancellationToken);
        lote!.Terminar();
        await unidadTrabajo.ConfirmarAsync([], cancellationToken);
    }

    private async Task ProcesarFilaAsync(Envio envio, int numero, CancellationToken ct)
    {
        while (true)
        {
            var fila = await lotes.ObtenerFilaAsync(envio.UniversidadId, envio.LoteId, numero, ct);
            if (fila is null || fila.Completada)
            {
                return;
            }

            try
            {
                await RegistrarFilaAsync(envio, fila, ct);
                return;
            }
            catch (ExcepcionReporteApiDuplicado)
            {
                // Otro proceso ganó la carrera: se relee la fila y esa beca ya cuenta como registrada.
            }
        }
    }

    private async Task RegistrarFilaAsync(Envio envio, FilaLoteReportes fila, CancellationToken ct)
    {
        if (!envio.PeriodoRegistrado)
        {
            await CerrarAsync(fila, MensajesSeguimiento.PeriodoNoRegistrado, ct);
            return;
        }

        var codigo = CodigoEstudiante.Normalizar(fila.CodigoEstudiante);
        if (codigo.Length == 0)
        {
            await CerrarAsync(fila, MensajesSeguimiento.CodigoEstudianteObligatorio, ct);
            return;
        }

        var persona = await codigos.ObtenerPersonaAsync(envio.UniversidadId, codigo, ct);
        var deLaPersona = persona is null
            ? []
            : await becas.ListarPorPersonaYUniversidadAsync(persona.Value, envio.UniversidadId, ct);
        if (deLaPersona.Count == 0)
        {
            await CerrarAsync(fila, MensajesSeguimiento.CodigoEstudianteDesconocido, ct);
            return;
        }

        var sinReporte = new List<ReferenciaBeca>();
        foreach (var beca in deLaPersona)
        {
            if (!await reportes.ExisteDeApiAsync(beca.BecaId, envio.Periodo, ct))
            {
                sinReporte.Add(beca);
            }
        }

        if (sinReporte.Count == 0)
        {
            await CerrarAsync(fila, MensajesSeguimiento.ReporteApiYaRegistrado, ct);
            return;
        }

        for (var i = 0; i < sinReporte.Count; i++)
        {
            var beca = sinReporte[i];
            var plazo = await plazos.ObtenerPorProgramaYPeriodoAsync(beca.ProgramaId, envio.Periodo, ct);

            RegistroReporte registro;
            try
            {
                registro = RegistroReporte.Crear(
                    beca,
                    envio.Periodo,
                    fila.Promedio,
                    fila.MateriasAprobadas,
                    fila.MateriasReprobadas,
                    fila.EstadoMatricula,
                    plazo,
                    envio.Entrega,
                    clasificador);
            }
            catch (ExcepcionDeDominio ex)
            {
                await CerrarAsync(fila, ex.Message, ct);
                return;
            }

            fila.AnotarRegistro(registro.Reporte, esElUltimo: i == sinReporte.Count - 1);
            await reportes.AgregarAsync(registro.Reporte, ct);
            await unidadTrabajo.ConfirmarDecisionAsync(registro.Decision, [registro.Evento], ct);
            registro.Reporte.LimpiarEventos();
        }
    }

    private async Task CerrarAsync(FilaLoteReportes fila, string motivo, CancellationToken ct)
    {
        fila.CerrarSinNuevos(motivo);
        await unidadTrabajo.ConfirmarAsync([], ct);
    }

    private sealed record Envio(
        Guid UniversidadId,
        Guid LoteId,
        CodigoPeriodo Periodo,
        EntregaReporte Entrega,
        bool PeriodoRegistrado);
}
