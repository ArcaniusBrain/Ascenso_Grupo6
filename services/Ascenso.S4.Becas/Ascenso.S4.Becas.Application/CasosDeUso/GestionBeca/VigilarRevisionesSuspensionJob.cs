using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>
/// Proceso programado de HU-21.3: avisa una sola vez al coordinador cuando llega (UTC-4) la fecha de revisión de una
/// suspensión que sigue vigente. Cada beca se confirma en su propia transacción; un conflicto de versión significa que
/// otra ejecución o una decisión simultánea ya la tocó, y se omite sin perder el aviso (se reevalúa en la próxima corrida).
/// No depende de Hangfire: Infrastructure lo agenda como tarea recurrente.
/// </summary>
public sealed class VigilarRevisionesSuspensionJob(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
{
    public const string NombreEventoIntegracion = "RevisionSuspensionAlcanzada.v1";

    /// <summary>Ejecuta una corrida y devuelve cuántos avisos quedaron en el Outbox.</summary>
    public async Task<int> EjecutarAsync(CancellationToken ct = default)
    {
        var ahoraUtc = reloj.AhoraUtc;
        var candidatas = await repositorio.ListarIdsConRevisionAlcanzadaAsync(reloj.HoyCaracas, ct);
        var avisos = 0;

        foreach (var becaId in candidatas)
        {
            var beca = await repositorio.ObtenerPorIdAsync(becaId, ct);
            if (beca is null || !beca.RequiereAvisoRevision(ahoraUtc))
            {
                continue;
            }

            var suspension = beca.MarcarAvisoRevisionEnviado(ahoraUtc);
            var evento = new EventoIntegracionSaliente(
                NombreEventoIntegracion,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new RevisionSuspensionAlcanzadaV1(
                    beca.Id,
                    beca.PostulanteId,
                    beca.ProgramaId,
                    suspension.Id,
                    suspension.Motivo.Texto,
                    suspension.FechaRevision!.Value,
                    GestionBecaComun.NombreTipo(suspension.Tipo)),
                CorrelationId: Guid.NewGuid(),
                OccurredAtUtc: ahoraUtc);

            try
            {
                await unidadTrabajo.ConfirmarAsync([evento], ct);
                beca.LimpiarEventos();
                avisos++;
            }
            catch (ExcepcionConflictoConcurrencia)
            {
                // Otra ejecución o una decisión simultánea modificó la beca; la próxima corrida la reevalúa.
            }
        }

        return avisos;
    }
}
