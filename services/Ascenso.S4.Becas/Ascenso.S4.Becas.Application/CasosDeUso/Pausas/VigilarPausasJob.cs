using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Pausas;

/// <summary>Resultado de una corrida de <see cref="VigilarPausasJob"/>.</summary>
public sealed record ResultadoVigilanciaPausas(int Avisos, int Vencidas);

/// <summary>
/// Proceso programado de HU-27.2 (DDD_v3.3 §16.2, <c>Beca.VencerPausa</c>; design.md §7). Por cada beca y en su propia
/// transacción: si la pausa venció (terminó en UTC-4 el día de vencimiento), deja la beca Inactiva con un
/// <see cref="RegistroDecision"/> INACTIVACION automático y <c>BecaInactivada.v1</c>; si no, y llegó el día de
/// vencimiento, avisa una sola vez al coordinador con <c>RevisionSuspensionAlcanzada.v1</c> de tipo PAUSA. Un conflicto
/// de versión (el coordinador reactivó a la vez) se omite: la corrida siguiente reevalúa el estado vigente.
/// No depende de Hangfire: Infrastructure lo agenda.
/// </summary>
public sealed class VigilarPausasJob(
    IConsultaPausasBeca consulta,
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
{
    public const string JustificacionVencimiento = "Pausa vencida sin reactivar: la beca queda Inactiva y sin ingresos (HU-27.2, C3).";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoVigilanciaPausas> EjecutarAsync(CancellationToken ct = default)
    {
        var ahoraUtc = reloj.AhoraUtc;
        var candidatas = await consulta.ListarIdsConPausaPorAvisarOVencidaAsync(reloj.HoyCaracas, ct);
        var avisos = 0;
        var vencidas = 0;

        foreach (var becaId in candidatas)
        {
            var beca = await repositorio.ObtenerPorIdAsync(becaId, ct);
            if (beca is null)
            {
                continue;
            }

            try
            {
                if (beca.PausaVencida(ahoraUtc))
                {
                    await VencerAsync(beca, ahoraUtc, ct);
                    vencidas++;
                }
                else if (beca.RequiereAvisoVencimientoPausa(ahoraUtc))
                {
                    await AvisarAsync(beca, ahoraUtc, ct);
                    avisos++;
                }
            }
            catch (ExcepcionConflictoConcurrencia)
            {
                // Otra ejecución o una decisión simultánea modificó la beca; la próxima corrida la reevalúa.
            }
        }

        return new ResultadoVigilanciaPausas(avisos, vencidas);
    }

    private async Task VencerAsync(Beca beca, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        var estadoAnterior = beca.Estado;
        var pausa = beca.VencerPausa(ahoraUtc);
        var correlationId = Guid.NewGuid();

        var registro = RegistroDecision.CrearAutomatica(
            TipoDecision.INACTIVACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ahoraUtc,
            JustificacionVencimiento,
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.SolicitudesPausa
                .Where(s => s.SuspensionId == pausa.Id)
                .Select(s => (Guid?)s.SolicitanteUsuarioId)
                .FirstOrDefault(),
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new { motivo = Beca.MotivoInactivacionPausaVencida, suspensionId = pausa.Id, fechaVencimiento = pausa.FechaRevision },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            PausasComun.EventoBecaInactivada,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaInactivadaV1(beca.Id, beca.PostulanteId, beca.ProgramaId, Beca.MotivoInactivacionPausaVencida),
            correlationId,
            ahoraUtc);

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], ct);
        beca.LimpiarEventos();
    }

    private async Task AvisarAsync(Beca beca, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        var pausa = beca.MarcarAvisoVencimientoPausaEnviado(ahoraUtc);

        var evento = new EventoIntegracionSaliente(
            PausasComun.EventoRevisionSuspensionAlcanzada,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new RevisionSuspensionAlcanzadaV1(
                beca.Id,
                beca.PostulanteId,
                beca.ProgramaId,
                pausa.Id,
                pausa.Motivo.Texto,
                pausa.FechaRevision!.Value,
                GestionBecaComun.NombreTipo(pausa.Tipo)),
            CorrelationId: Guid.NewGuid(),
            OccurredAtUtc: ahoraUtc);

        await unidadTrabajo.ConfirmarAsync([evento], ct);
        beca.LimpiarEventos();
    }
}
