using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Consultas;

/// <summary>
/// Repositorio EF Core del agregado <see cref="Consulta"/> en PostgreSQL (<c>s6_comunicaciones</c>).
/// </summary>
public sealed class RepositorioConsultasEfCore : IRepositorioConsultas
{
    private readonly ComunicacionesDbContext _db;

    public RepositorioConsultasEfCore(ComunicacionesDbContext db) => _db = db;

    public Task<Consulta?> ObtenerPorIdAsync(Guid consultaId, CancellationToken ct = default) =>
        _db.Consultas
            .Include(c => c.Mensajes)
            .FirstOrDefaultAsync(c => c.Id == consultaId, ct);

    public Task<(IReadOnlyList<Consulta> Items, int Total)> ListarPorAutorAsync(
        Guid autorUsuarioId,
        EstadoConsulta? estado,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        var query = _db.Consultas
            .AsNoTracking()
            .Include(c => c.Mensajes)
            .Where(c => c.AutorUsuarioId == autorUsuarioId);

        return EjecutarPaginadoAsync(query, estado, programaId, pagina, tamanoPagina, ct);
    }

    public async Task<(IReadOnlyList<Consulta> Items, int Total)> ListarPorProgramasAsync(
        IReadOnlyCollection<Guid> programasAsignados,
        EstadoConsulta? estado,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        if (programasAsignados.Count == 0)
        {
            return ([], 0);
        }

        var programas = programasAsignados.ToArray();
        var query = _db.Consultas
            .AsNoTracking()
            .Include(c => c.Mensajes)
            .Where(c => programas.Contains(c.ProgramaId));

        return await EjecutarPaginadoAsync(query, estado, programaId, pagina, tamanoPagina, ct);
    }

    public Task AgregarAsync(Consulta consulta, CancellationToken ct = default) =>
        _db.Consultas.AddAsync(consulta, ct).AsTask();

    private async Task<(IReadOnlyList<Consulta> Items, int Total)> EjecutarPaginadoAsync(
        IQueryable<Consulta> query,
        EstadoConsulta? estado,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct)
    {
        if (estado.HasValue)
        {
            query = query.Where(c => c.Estado == estado.Value);
        }

        if (programaId.HasValue)
        {
            query = query.Where(c => c.ProgramaId == programaId.Value);
        }

        var total = await query.CountAsync(ct);
        if (total == 0)
        {
            return ([], 0);
        }

        if (_db.Database.IsNpgsql())
        {
            var items = await query
                .OrderByDescending(c => c.ActualizadaEnUtc)
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .ToListAsync(ct);

            return (items, total);
        }

        // SQLite en pruebas de integración no soporta ORDER BY DateTimeOffset en SQL.
        var todos = await query.ToListAsync(ct);
        var paginados = todos
            .OrderByDescending(c => c.ActualizadaEnUtc)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToList();

        return (paginados, total);
    }
}

/// <summary>
/// Adaptador de lectura local sobre <c>s6_comunicaciones.notif_correlacion_referencias</c>
/// para validar postulaciones y becas propias (incluidas <c>Inactiva</c>, R30) sin consultar S3 ni S4.
/// </summary>
public sealed class ConsultaReferenciasLocalAdapter : IConsultaReferenciasConsultas
{
    private const string TipoPostulacion = "POSTULACION";
    private const string TipoBeca = "BECA";

    private readonly ComunicacionesDbContext _db;

    public ConsultaReferenciasLocalAdapter(ComunicacionesDbContext db) => _db = db;

    public async Task<IReadOnlyList<ReferenciaConsultaDto>> ListarReferenciasPorUsuarioAsync(
        Guid usuarioId,
        CancellationToken ct = default)
    {
        var filas = await _db.NotifCorrelacionReferencias
            .AsNoTracking()
            .Where(r => r.PostulanteId == usuarioId
                        && (r.TipoReferencia == TipoPostulacion || r.TipoReferencia == TipoBeca))
            .ToListAsync(ct);

        return filas
            .Select(Mapear)
            .Where(r => r is not null)
            .Cast<ReferenciaConsultaDto>()
            .ToList();
    }

    public async Task<ReferenciaConsultaDto?> ObtenerReferenciaAsync(
        TipoSujetoConsulta tipo,
        Guid referenciaId,
        CancellationToken ct = default)
    {
        var tipoTexto = tipo == TipoSujetoConsulta.POSTULACION ? TipoPostulacion : TipoBeca;
        var fila = await _db.NotifCorrelacionReferencias
            .AsNoTracking()
            .FirstOrDefaultAsync(
                r => r.TipoReferencia == tipoTexto && r.ReferenciaId == referenciaId,
                ct);

        return fila is null ? null : Mapear(fila);
    }

    private static ReferenciaConsultaDto? Mapear(CorrelacionReferenciaNotificacionEntidad entidad)
    {
        if (string.Equals(entidad.TipoReferencia, TipoPostulacion, StringComparison.OrdinalIgnoreCase))
        {
            return new ReferenciaConsultaDto(
                TipoSujetoConsulta.POSTULACION,
                entidad.ReferenciaId,
                entidad.PostulanteId,
                entidad.ProgramaId,
                entidad.EstadoActual);
        }

        if (string.Equals(entidad.TipoReferencia, TipoBeca, StringComparison.OrdinalIgnoreCase))
        {
            return new ReferenciaConsultaDto(
                TipoSujetoConsulta.BECA,
                entidad.ReferenciaId,
                entidad.PostulanteId,
                entidad.ProgramaId,
                entidad.EstadoActual);
        }

        return null;
    }
}

/// <summary>
/// Implementación por defecto sin efecto para contextos de infraestructura sin hub SignalR activo.
/// La capa Api sobrescribe este puerto con <c>NotificadorTiempoRealSignalR</c>.
/// </summary>
public sealed class NotificadorTiempoRealNulo : INotificadorTiempoRealConsultas
{
    public Task NotificarConsultaCreadaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task NotificarRespuestaRegistradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task NotificarConsultaCerradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) =>
        Task.CompletedTask;
}
