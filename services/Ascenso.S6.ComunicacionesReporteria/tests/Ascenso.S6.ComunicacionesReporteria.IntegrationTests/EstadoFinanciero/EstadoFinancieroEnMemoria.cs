using System.Collections.Concurrent;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;

/// <summary>
/// Doble de prueba en memoria para RF-23 (replica exactamente la idempotencia y tolerancia a desorden de
/// <see cref="ProyeccionEstadoFinancieroMongo"/> para ejecutar pruebas rápidas sin Docker).
/// </summary>
public sealed class EstadoFinancieroEnMemoria
    : IProyeccionEstadoFinanciero,
      IRepositorioExportacionesFinancieras,
      IAlmacenamientoExportacionFinanciera,
      IEscritorProyeccionEstadoFinanciero
{
    private readonly object _lock = new();
    private readonly HashSet<string> _inbox = [];
    private readonly Dictionary<Guid, HechoAporteFinanciero> _aportes = [];
    private readonly Dictionary<Guid, OfertaEstado> _ofertas = [];
    private readonly Dictionary<Guid, BecaEstado> _becas = [];
    private readonly Dictionary<Guid, HechoRenovacionFinanciera> _renovaciones = [];
    private readonly Dictionary<Guid, PagoEstado> _pagos = [];
    private readonly ConcurrentDictionary<Guid, SnapshotEstadoFinanciero> _snapshots = new();
    private readonly ConcurrentDictionary<Guid, ExportacionEstadoFinanciero> _exportaciones = new();
    private readonly ConcurrentDictionary<Guid, ArchivoExportacionFinanciera> _archivos = new();

    public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var aportes = _aportes.Values.Where(a => a.ProgramaId == programaId).ToList();
            var ofertas = _ofertas.Values
                .Where(o => o.ProgramaId == programaId)
                .Select(o => new HechoOfertaFinanciera(o.OfertaId, o.ProgramaId, o.MontoTotalReservado, o.MontoTotalAceptado, o.Moneda, o.Estado))
                .ToList();
            var becas = _becas.Values
                .Where(b => b.ProgramaId == programaId)
                .Select(b => new HechoBecaFinanciera(b.BecaId, b.ProgramaId, b.Moneda, b.Transiciones.ToList(), b.MontoNoDesembolsadoRevocado))
                .ToList();
            var becaIds = becas.Select(b => b.BecaId).ToHashSet();
            var renovaciones = _renovaciones.Values.Where(r => r.ProgramaId == programaId).ToList();
            var pagos = _pagos.Values
                .Where(p => p.ProgramaId == programaId || becaIds.Contains(p.BecaId))
                .Select(p => new HechoPagoFinanciero(
                    p.PagoId, p.BecaId, p.ProgramaId, p.Monto, p.Moneda, p.Confirmado, p.Incidencia,
                    p.DesembolsoId, p.FechaPago, p.Destinatario, p.CodigoPeriodo))
                .ToList();

            return Task.FromResult(new DatosEstadoFinanciero(programaId, aportes, ofertas, becas, renovaciones, pagos));
        }
    }

    public Task GuardarSnapshotAsync(SnapshotEstadoFinanciero snapshot, CancellationToken ct = default)
    {
        _snapshots[snapshot.SnapshotId] = snapshot;
        return Task.CompletedTask;
    }

    public Task<SnapshotEstadoFinanciero?> ObtenerSnapshotAsync(Guid snapshotId, CancellationToken ct = default) =>
        Task.FromResult(_snapshots.GetValueOrDefault(snapshotId));

    public Task GuardarExportacionAsync(ExportacionEstadoFinanciero exportacion, CancellationToken ct = default)
    {
        _exportaciones[exportacion.ExportacionId] = exportacion;
        return Task.CompletedTask;
    }

    public Task<ExportacionEstadoFinanciero?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default) =>
        Task.FromResult(_exportaciones.GetValueOrDefault(exportacionId));

    public Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            _exportaciones.Values
                .Where(e => e.Estado == EstadoExportacionFinanciera.PREPARANDO)
                .Select(e => e.ExportacionId)
                .ToList());

    public Task GuardarArchivoAsync(ArchivoExportacionFinanciera archivo, CancellationToken ct = default)
    {
        _archivos[archivo.ExportacionId] = archivo;
        return Task.CompletedTask;
    }

    public Task<ArchivoExportacionFinanciera?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default) =>
        Task.FromResult(_archivos.GetValueOrDefault(exportacionId));

    public Task<bool> ExisteInboxAsync(string idInbox, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_inbox.Contains(idInbox));
        }
    }

    public Task RegistrarInboxAsync(string idInbox, string consumidor, Guid eventId, string eventType, DateTime procesadoEnUtc, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _inbox.Add(idInbox);
        }

        return Task.CompletedTask;
    }

    public Task UpsertAporteAsync(Guid aporteId, Guid programaId, string codigoPeriodo, decimal monto, string moneda, DateTime registradoEnUtc, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _aportes[aporteId] = new HechoAporteFinanciero(aporteId, programaId, codigoPeriodo, monto, moneda);
        }

        return Task.CompletedTask;
    }

    public Task UpsertOfertaEmitidaAsync(Guid ofertaId, Guid programaId, decimal montoTotalReservado, string moneda, DateTime ocurridoEnUtc, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_ofertas.TryGetValue(ofertaId, out var existente))
            {
                existente.ProgramaId = programaId;
                existente.MontoTotalReservado = montoTotalReservado;
                existente.Moneda = moneda;
            }
            else
            {
                _ofertas[ofertaId] = new OfertaEstado
                {
                    OfertaId = ofertaId,
                    ProgramaId = programaId,
                    MontoTotalReservado = montoTotalReservado,
                    Moneda = moneda,
                    Estado = EstadoOfertaFinanciera.PENDIENTE
                };
            }
        }

        return Task.CompletedTask;
    }

    public Task MarcarOfertaFinalAsync(Guid ofertaId, Guid programaId, EstadoOfertaFinanciera estadoFinal, decimal montoTotal, string moneda, DateTime ocurridoEnUtc, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_ofertas.TryGetValue(ofertaId, out var existente))
            {
                existente = new OfertaEstado
                {
                    OfertaId = ofertaId,
                    MontoTotalReservado = montoTotal
                };
                _ofertas[ofertaId] = existente;
            }

            existente.ProgramaId = programaId;
            existente.Moneda = moneda;
            existente.Estado = estadoFinal;
            if (estadoFinal == EstadoOfertaFinanciera.ACEPTADA)
            {
                existente.MontoTotalAceptado = montoTotal;
            }
        }

        return Task.CompletedTask;
    }

    public Task AgregarTransicionBecaAsync(Guid becaId, Guid programaId, Guid eventId, EstadoBecaFinanciera estado, DateTime ocurridoEnUtc, decimal? montoNoDesembolsadoRevocado, string? moneda, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_becas.TryGetValue(becaId, out var existente))
            {
                existente = new BecaEstado { BecaId = becaId };
                _becas[becaId] = existente;
            }

            existente.ProgramaId = programaId;
            if (!string.IsNullOrWhiteSpace(moneda))
            {
                existente.Moneda = moneda;
            }

            if (montoNoDesembolsadoRevocado.HasValue)
            {
                existente.MontoNoDesembolsadoRevocado = montoNoDesembolsadoRevocado.Value;
            }

            if (existente.Transiciones.All(t => t.EventId != eventId))
            {
                existente.Transiciones.Add(new TransicionBecaFinanciera(
                    eventId,
                    estado,
                    new DateTimeOffset(DateTime.SpecifyKind(ocurridoEnUtc, DateTimeKind.Utc))));
            }
        }

        return Task.CompletedTask;
    }

    public Task UpsertRenovacionSolicitadaAsync(Guid solicitudRenovacionId, Guid becaId, Guid programaId, string codigoPeriodo, bool excedeDuracionOriginal, decimal monto, string moneda, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_renovaciones.TryGetValue(solicitudRenovacionId, out var existente))
            {
                _renovaciones[solicitudRenovacionId] = existente with
                {
                    BecaId = becaId,
                    ProgramaId = programaId,
                    CodigoPeriodo = codigoPeriodo,
                    ExcedeDuracionOriginal = excedeDuracionOriginal,
                    Monto = monto,
                    Moneda = moneda
                };
            }
            else
            {
                _renovaciones[solicitudRenovacionId] = new HechoRenovacionFinanciera(
                    solicitudRenovacionId, becaId, programaId, codigoPeriodo, excedeDuracionOriginal, monto, moneda,
                    EstadoRenovacionFinanciera.PENDIENTE);
            }
        }

        return Task.CompletedTask;
    }

    public Task MarcarRenovacionFinalAsync(Guid solicitudRenovacionId, Guid becaId, Guid programaId, string codigoPeriodo, bool excedeDuracionOriginal, decimal monto, string moneda, EstadoRenovacionFinanciera estadoFinal, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _renovaciones[solicitudRenovacionId] = new HechoRenovacionFinanciera(
                solicitudRenovacionId, becaId, programaId, codigoPeriodo, excedeDuracionOriginal, monto, moneda, estadoFinal);
        }

        return Task.CompletedTask;
    }

    public Task UpsertPagoConfirmadoAsync(
        Guid pagoId,
        Guid becaId,
        Guid programaId,
        decimal monto,
        string moneda,
        CancellationToken ct = default,
        Guid? desembolsoId = null,
        DateOnly? fechaPago = null,
        string? destinatario = null,
        string? codigoPeriodo = null)
    {
        lock (_lock)
        {
            if (!_pagos.TryGetValue(pagoId, out var existente))
            {
                existente = new PagoEstado { PagoId = pagoId };
                _pagos[pagoId] = existente;
            }

            existente.BecaId = becaId;
            existente.ProgramaId = programaId;
            existente.Monto = monto;
            existente.Moneda = moneda;
            existente.Confirmado = true;
            if (desembolsoId.HasValue && desembolsoId.Value != Guid.Empty) existente.DesembolsoId = desembolsoId.Value;
            if (fechaPago.HasValue) existente.FechaPago = fechaPago.Value;
            if (!string.IsNullOrWhiteSpace(destinatario)) existente.Destinatario = destinatario.Trim();
            if (!string.IsNullOrWhiteSpace(codigoPeriodo)) existente.CodigoPeriodo = codigoPeriodo.Trim();
        }

        return Task.CompletedTask;
    }

    public Task MarcarIncidenciaPagoAsync(Guid pagoId, Guid becaId, string incidencia, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_pagos.TryGetValue(pagoId, out var existente))
            {
                existente = new PagoEstado
                {
                    PagoId = pagoId,
                    Confirmado = false,
                    Monto = 0m,
                    Moneda = CalculadoraEstadoFinanciero.MonedaPorDefecto
                };
                _pagos[pagoId] = existente;
            }

            existente.BecaId = becaId;
            existente.Incidencia = incidencia;
        }

        return Task.CompletedTask;
    }

    private sealed class OfertaEstado
    {
        public Guid OfertaId { get; set; }
        public Guid ProgramaId { get; set; }
        public decimal MontoTotalReservado { get; set; }
        public decimal? MontoTotalAceptado { get; set; }
        public string Moneda { get; set; } = "USD";
        public EstadoOfertaFinanciera Estado { get; set; }
    }

    private sealed class BecaEstado
    {
        public Guid BecaId { get; set; }
        public Guid ProgramaId { get; set; }
        public string? Moneda { get; set; }
        public List<TransicionBecaFinanciera> Transiciones { get; } = [];
        public decimal? MontoNoDesembolsadoRevocado { get; set; }
    }

    private sealed class PagoEstado
    {
        public Guid PagoId { get; set; }
        public Guid BecaId { get; set; }
        public Guid? ProgramaId { get; set; }
        public decimal Monto { get; set; }
        public string Moneda { get; set; } = "USD";
        public bool Confirmado { get; set; }
        public string? Incidencia { get; set; }
        public Guid? DesembolsoId { get; set; }
        public DateOnly? FechaPago { get; set; }
        public string? Destinatario { get; set; }
        public string? CodigoPeriodo { get; set; }
    }
}
