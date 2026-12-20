using System.Collections.Concurrent;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Auditoria;

/// <summary>
/// Doble de prueba en memoria para RF-36: replica la inserción append-only, el Inbox, la correlación de método
/// por pagoId y el cruce de programas conocidos con <see cref="EstadoFinancieroEnMemoria"/>.
/// </summary>
public sealed class AuditoriaEnMemoria
    : IConsultaAuditoriaDecisiones,
      IProyeccionAuditoriaFondos,
      IRepositorioExportacionesAuditoria,
      IAlmacenamientoExportacionAuditoria,
      IEscritorProyeccionAuditoria
{
    private readonly object _lock = new();
    private readonly HashSet<string> _inbox = [];
    private readonly Dictionary<string, DecisionAuditoriaDocumento> _decisiones = [];
    private readonly ConcurrentDictionary<Guid, ExportacionAuditoria> _exportaciones = new();
    private readonly ConcurrentDictionary<Guid, ArchivoExportacionAuditoria> _archivos = new();
    private readonly HashSet<Guid> _programasFinancieros = [];
    private readonly EstadoFinancieroEnMemoria _financiero;

    public bool SimularFalloCargaFondos { get; set; }

    public AuditoriaEnMemoria(EstadoFinancieroEnMemoria financiero)
    {
        _financiero = financiero;
    }

    public void RegistrarProgramaConocido(Guid programaId)
    {
        lock (_lock)
        {
            _programasFinancieros.Add(programaId);
        }
    }

    public IReadOnlyList<DecisionAuditoriaDocumento> ObtenerDocumentosCrudos()
    {
        lock (_lock)
        {
            return _decisiones.Values.ToList();
        }
    }

    public Task<IReadOnlyList<DecisionAuditoriaEntrada>> ConsultarDecisionesAsync(
        Guid? programaId,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            var pid = programaId?.ToString("D");
            var lista = _decisiones.Values
                .Where(d => pid is null || string.Equals(d.ProgramaId, pid, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.OcurridoEnUtc)
                .ThenBy(d => d.RegistroDecisionId)
                .Select(d => new DecisionAuditoriaEntrada(
                    Guid.Parse(d.RegistroDecisionId),
                    d.TipoDecision,
                    d.TipoSujeto,
                    d.SujetoId,
                    string.IsNullOrWhiteSpace(d.ProgramaId) ? null : Guid.Parse(d.ProgramaId),
                    string.IsNullOrWhiteSpace(d.ActorUsuarioId) ? null : Guid.Parse(d.ActorUsuarioId),
                    d.ActorRol,
                    d.ActorEsSistema,
                    new DateTimeOffset(DateTime.SpecifyKind(d.OcurridoEnUtc, DateTimeKind.Utc)),
                    d.Justificacion,
                    d.EstadoAnterior,
                    d.EstadoNuevo,
                    d.ServicioOrigen))
                .ToList();

            return Task.FromResult<IReadOnlyList<DecisionAuditoriaEntrada>>(lista);
        }
    }

    public Task<bool> ExistenDecisionesAsync(Guid? programaId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var pid = programaId?.ToString("D");
            return Task.FromResult(
                _decisiones.Values.Any(d => pid is null || string.Equals(d.ProgramaId, pid, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public Task<IReadOnlyDictionary<Guid, string>> ObtenerMetodosPorPagoAsync(
        IReadOnlyCollection<Guid> pagoIds,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ids = pagoIds.Select(p => p.ToString("D")).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var resultado = new Dictionary<Guid, string>();

            var docs = _decisiones.Values
                .Where(d => d.PagoIdExtraido is not null
                            && ids.Contains(d.PagoIdExtraido)
                            && !string.IsNullOrWhiteSpace(d.MetodoPagoExtraido))
                .OrderBy(d => string.Equals(d.TipoDecision, "PAGO_CONFIRMADO", StringComparison.OrdinalIgnoreCase) ? 1 : 0);

            foreach (var doc in docs)
            {
                if (Guid.TryParse(doc.PagoIdExtraido, out var pagoId))
                {
                    resultado[pagoId] = doc.MetodoPagoExtraido!.Trim();
                }
            }

            return Task.FromResult<IReadOnlyDictionary<Guid, string>>(resultado);
        }
    }

    public Task<bool> ExisteProgramaAsync(Guid programaId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var pid = programaId.ToString("D");
            return Task.FromResult(
                _programasFinancieros.Contains(programaId)
                || _decisiones.Values.Any(d => string.Equals(d.ProgramaId, pid, StringComparison.OrdinalIgnoreCase)));
        }
    }

    public Task<IReadOnlyList<Guid>> ListarProgramasConocidosAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            var ids = _programasFinancieros
                .Union(_decisiones.Values
                    .Where(d => !string.IsNullOrWhiteSpace(d.ProgramaId))
                    .Select(d => Guid.Parse(d.ProgramaId!)))
                .OrderBy(id => id)
                .ToList();

            return Task.FromResult<IReadOnlyList<Guid>>(ids);
        }
    }

    public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default)
    {
        if (SimularFalloCargaFondos)
        {
            throw new InvalidOperationException("Fallo simulado al cargar hechos financieros.");
        }

        return _financiero.CargarHechosProgramaAsync(programaId, ct);
    }

    public Task GuardarExportacionAsync(ExportacionAuditoria exportacion, CancellationToken ct = default)
    {
        _exportaciones[exportacion.ExportacionId] = exportacion;
        return Task.CompletedTask;
    }

    public Task<ExportacionAuditoria?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default) =>
        Task.FromResult(_exportaciones.GetValueOrDefault(exportacionId));

    public Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            _exportaciones.Values
                .Where(e => e.Estado == EstadoExportacionAuditoria.PREPARANDO)
                .Select(e => e.ExportacionId)
                .ToList());

    public Task GuardarArchivoAsync(ArchivoExportacionAuditoria archivo, CancellationToken ct = default)
    {
        _archivos[archivo.ExportacionId] = archivo;
        return Task.CompletedTask;
    }

    public Task<ArchivoExportacionAuditoria?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default) =>
        Task.FromResult(_archivos.GetValueOrDefault(exportacionId));

    public Task<bool> ExisteInboxAsync(string idInbox, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_inbox.Contains(idInbox));
        }
    }

    public Task RegistrarInboxAsync(
        string idInbox,
        string consumidor,
        Guid eventId,
        string eventType,
        DateTime procesadoEnUtc,
        CancellationToken ct = default)
    {
        lock (_lock)
        {
            _inbox.Add(idInbox);
        }

        return Task.CompletedTask;
    }

    public Task InsertarDecisionSiNoExisteAsync(DecisionAuditoriaDocumento documento, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _decisiones.TryAdd(documento.RegistroDecisionId, documento);
        }

        return Task.CompletedTask;
    }
}
