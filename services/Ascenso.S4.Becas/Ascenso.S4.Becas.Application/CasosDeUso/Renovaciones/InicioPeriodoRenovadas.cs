using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>Resultado de una corrida del inicio de periodo.</summary>
public sealed record ResultadoInicioPeriodo(int Activadas, int Omitidas, int Completados, int Reemplazados);

/// <summary>
/// Proceso programado que pasa a Activa las becas Renovada cuando S2 marca como actual el periodo renovado (HU-38.2,
/// HU-26.2; DDD §15.2 y §16.4e). Toma el inicio pendiente más reciente; los anteriores quedan reemplazados sin tocar
/// becas, porque solo cuenta el periodo que quedó actual (HU-38.2 E6). Recorre las candidatas en páginas y procesa
/// cada beca en su propia transacción con su <see cref="RegistroDecision"/> ACTIVACION automático y
/// <c>BecaActivada.v1</c>. Es idempotente y reanudable: el dominio no vuelve a activar una beca que ya no está Renovada
/// (HU-38.2 E10). No depende de Hangfire: Infrastructure lo agenda como tarea recurrente (Anexo A HU-38.2).
/// </summary>
public sealed class ProcesarInicioPeriodoJob(
    IInicioPeriodoRepositorio inicios,
    IConsultaInicioPeriodo consultas,
    IBecaRepository becas,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
{
    public const string NombreEventoIntegracion = "BecaActivada.v1";
    public const string OrigenInicioPeriodo = "INICIO_PERIODO";
    public const int TamanoPagina = 100;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoInicioPeriodo> EjecutarAsync(CancellationToken ct = default)
    {
        var ahoraUtc = reloj.AhoraUtc;
        var pendientes = await inicios.ListarPendientesAsync(ct);
        if (pendientes.Count == 0)
        {
            return new ResultadoInicioPeriodo(0, 0, 0, 0);
        }

        var ultimoMarcado = await inicios.ObtenerUltimoMarcadoUtcAsync(ct);
        var vigente = pendientes
            .Where(p => p.MarcadoEnUtc == ultimoMarcado)
            .OrderByDescending(p => p.MarcadoEnUtc)
            .FirstOrDefault();

        var reemplazados = 0;
        foreach (var anterior in pendientes.Where(p => p.Id != vigente?.Id))
        {
            await inicios.MarcarReemplazadoAsync(anterior.Id, ahoraUtc, ct);
            reemplazados++;
        }

        if (vigente is null)
        {
            // El periodo marcado más reciente ya se aplicó: los pendientes eran más antiguos.
            return new ResultadoInicioPeriodo(0, 0, 0, reemplazados);
        }

        var periodo = new CodigoPeriodo(vigente.CodigoPeriodo);
        var activadas = 0;
        var omitidas = 0;
        Guid? despuesDe = null;

        while (true)
        {
            var pagina = await consultas.ListarIdsCandidatasInicioPeriodoAsync(periodo.Valor, despuesDe, TamanoPagina, ct);

            foreach (var becaId in pagina)
            {
                switch (await ActivarAsync(becaId, periodo, ahoraUtc, ct))
                {
                    case true:
                        activadas++;
                        break;
                    case false:
                        omitidas++;
                        break;
                }
            }

            if (pagina.Count < TamanoPagina)
            {
                break;
            }

            despuesDe = pagina[^1];
        }

        var completados = 0;
        if (omitidas == 0)
        {
            await inicios.MarcarCompletadoAsync(vigente.Id, ahoraUtc, ct);
            completados = 1;
        }

        return new ResultadoInicioPeriodo(activadas, omitidas, completados, reemplazados);
    }

    /// <summary>true si activó; false si chocó por concurrencia (se reintenta en otra corrida); null si no correspondía.</summary>
    private async Task<bool?> ActivarAsync(Guid becaId, CodigoPeriodo periodo, DateTimeOffset ahoraUtc, CancellationToken ct)
    {
        var beca = await becas.ObtenerPorIdAsync(becaId, ct);
        if (beca is null)
        {
            return null;
        }

        var estadoAnterior = beca.Estado;
        if (!beca.IniciarNuevoPeriodo(periodo, ahoraUtc))
        {
            return null;
        }

        var correlationId = Guid.NewGuid();
        var registro = RegistroDecision.CrearAutomatica(
            TipoDecision.ACTIVACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ahoraUtc,
            MensajesBeca.InicioPeriodoRenovado(periodo.Valor),
            RenovacionesComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(new { codigoPeriodo = periodo.Valor, origen = OrigenInicioPeriodo }, JsonOptions));

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaActivadaV1(beca.Id, beca.PostulanteId, beca.ProgramaId, periodo.Valor, beca.UniversidadId),
            correlationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], ct);
            beca.LimpiarEventos();
            return true;
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            // Otra decisión simultánea modificó la beca; la próxima corrida la reevalúa.
            return false;
        }
    }
}
