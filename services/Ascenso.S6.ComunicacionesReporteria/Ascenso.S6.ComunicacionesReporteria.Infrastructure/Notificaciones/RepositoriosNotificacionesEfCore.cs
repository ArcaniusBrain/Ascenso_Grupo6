using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;

public sealed class RepositorioNotificacionesEfCore : IRepositorioNotificaciones
{
    private readonly ComunicacionesDbContext _db;

    public RepositorioNotificacionesEfCore(ComunicacionesDbContext db) => _db = db;

    public Task<ConfiguracionNotificacionPrograma?> ObtenerConfiguracionPorProgramaAsync(
        Guid programaId,
        CancellationToken ct = default) =>
        _db.ConfiguracionesNotificacionPrograma
            .FirstOrDefaultAsync(x => x.ProgramaId == programaId, ct);

    public async Task<IReadOnlyList<ConfiguracionNotificacionPrograma>> ListarConfiguracionesConRecordatoriosAsync(
        CancellationToken ct = default)
    {
        var todas = await _db.ConfiguracionesNotificacionPrograma
            .AsNoTracking()
            .ToListAsync(ct);

        return todas.Where(c => c.DiasAnticipacionRecordatorio.Count > 0).ToArray();
    }

    public Task AgregarConfiguracionAsync(
        ConfiguracionNotificacionPrograma configuracion,
        CancellationToken ct = default) =>
        _db.ConfiguracionesNotificacionPrograma.AddAsync(configuracion, ct).AsTask();

    public Task<RegistroEnvio?> ObtenerEnvioPorIdAsync(
        Guid envioId,
        CancellationToken ct = default) =>
        _db.RegistrosEnvio.FirstOrDefaultAsync(x => x.Id == envioId, ct);

    public Task<bool> ExisteEnvioPorClaveAsync(
        ClaveIdempotenciaEnvio clave,
        CancellationToken ct = default) =>
        _db.RegistrosEnvio
            .AsNoTracking()
            .AnyAsync(x =>
                x.DestinatarioId == clave.DestinatarioId
                && x.Hito == clave.Hito
                && x.AnticipacionDias == clave.AnticipacionDias
                && x.SujetoId == clave.SujetoId
                && x.Canal == clave.Canal, ct);

    public async Task<IReadOnlySet<ClaveIdempotenciaEnvio>> ObtenerClavesExistentesAsync(
        IReadOnlyCollection<ClaveIdempotenciaEnvio> claves,
        CancellationToken ct = default)
    {
        if (claves.Count == 0)
        {
            return new HashSet<ClaveIdempotenciaEnvio>();
        }

        var destinatarios = claves.Select(c => c.DestinatarioId).Distinct().ToArray();
        var hitos = claves.Select(c => c.Hito).Distinct().ToArray();
        var buscadas = claves.ToHashSet();

        var candidatos = await _db.RegistrosEnvio
            .AsNoTracking()
            .Where(x => destinatarios.Contains(x.DestinatarioId) && hitos.Contains(x.Hito))
            .Select(x => new ClaveIdempotenciaEnvio(x.DestinatarioId, x.Hito, x.AnticipacionDias, x.SujetoId, x.Canal))
            .ToListAsync(ct);

        return candidatos.Where(buscadas.Contains).ToHashSet();
    }

    public Task AgregarEnvioAsync(RegistroEnvio envio, CancellationToken ct = default) =>
        _db.RegistrosEnvio.AddAsync(envio, ct).AsTask();

    public Task AgregarEnviosAsync(IEnumerable<RegistroEnvio> envios, CancellationToken ct = default) =>
        _db.RegistrosEnvio.AddRangeAsync(envios, ct);

    public async Task<IReadOnlyList<RegistroEnvio>> ListarEnviosPendientesAsync(
        int tamanoLote,
        CancellationToken ct = default)
    {
        var limite = Math.Clamp(tamanoLote, 1, 1000);
        return await _db.RegistrosEnvio
            .Where(x => x.Estado == EstadoEnvio.PENDIENTE)
            .OrderBy(x => x.Id)
            .Take(limite)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RegistroEnvio>> ListarEnviosFallidosPorLoteAsync(
        Guid loteId,
        CancellationToken ct = default)
    {
        var lista = await _db.RegistrosEnvio
            .Where(x => x.LoteId == loteId && x.Estado == EstadoEnvio.FALLIDO)
            .ToListAsync(ct);

        return lista.OrderBy(x => x.CreadoEnUtc).ToArray();
    }

    public async Task<IReadOnlyList<RegistroEnvio>> ConsultarRegistrosEnvioAsync(
        Guid? programaId,
        Guid? loteId,
        EstadoEnvio? estado,
        string? hito,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default)
    {
        var query = _db.RegistrosEnvio.AsNoTracking().AsQueryable();

        if (programaId.HasValue)
        {
            query = query.Where(x => x.ProgramaId == programaId.Value);
        }

        if (loteId.HasValue)
        {
            query = query.Where(x => x.LoteId == loteId.Value);
        }

        if (estado.HasValue)
        {
            query = query.Where(x => x.Estado == estado.Value);
        }

        if (!string.IsNullOrWhiteSpace(hito))
        {
            var hitoNormalizado = hito.Trim().ToUpperInvariant();
            query = query.Where(x => x.Hito == hitoNormalizado);
        }

        // En SQLite DateTimeOffset no se ordena directamente en SQL; ordenamos en memoria si es necesario o por Id/CreadoEnUtc.
        var lista = await query.ToListAsync(ct);
        return lista
            .OrderByDescending(x => x.CreadoEnUtc)
            .Skip((pagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToArray();
    }
}

public sealed class RepositorioCorrelacionNotificacionesEfCore : IRepositorioCorrelacionNotificaciones
{
    private readonly ComunicacionesDbContext _db;

    public RepositorioCorrelacionNotificacionesEfCore(ComunicacionesDbContext db) => _db = db;

    public async Task<ContactoUsuarioNotificacion?> ObtenerContactoUsuarioAsync(
        Guid usuarioId,
        CancellationToken ct = default)
    {
        var entidad = await _db.NotifContactosUsuario
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.UsuarioId == usuarioId, ct);

        return entidad is null
            ? null
            : new ContactoUsuarioNotificacion(
                entidad.UsuarioId,
                entidad.Correo,
                entidad.Telefono,
                entidad.TipoUsuario,
                entidad.NombreCompleto);
    }

    public async Task<IReadOnlyDictionary<Guid, ContactoUsuarioNotificacion>> ObtenerContactosUsuariosAsync(
        IReadOnlyCollection<Guid> usuarioIds,
        CancellationToken ct = default)
    {
        if (usuarioIds.Count == 0)
        {
            return new Dictionary<Guid, ContactoUsuarioNotificacion>();
        }

        var ids = usuarioIds.Distinct().ToArray();
        var lista = await _db.NotifContactosUsuario
            .AsNoTracking()
            .Where(x => ids.Contains(x.UsuarioId))
            .ToListAsync(ct);

        return lista.ToDictionary(
            x => x.UsuarioId,
            x => new ContactoUsuarioNotificacion(x.UsuarioId, x.Correo, x.Telefono, x.TipoUsuario, x.NombreCompleto));
    }

    public async Task UpsertContactoUsuarioAsync(
        ContactoUsuarioNotificacion contacto,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        var existente = await _db.NotifContactosUsuario
            .FirstOrDefaultAsync(x => x.UsuarioId == contacto.UsuarioId, ct);

        if (existente is null)
        {
            await _db.NotifContactosUsuario.AddAsync(new ContactoUsuarioNotificacionEntidad
            {
                UsuarioId = contacto.UsuarioId,
                Correo = contacto.Correo,
                Telefono = contacto.Telefono,
                TipoUsuario = contacto.TipoUsuario,
                NombreCompleto = contacto.NombreCompleto,
                ActualizadoEnUtc = ahoraUtc
            }, ct);
        }
        else
        {
            existente.Correo = contacto.Correo ?? existente.Correo;
            existente.Telefono = contacto.Telefono ?? existente.Telefono;
            existente.TipoUsuario = contacto.TipoUsuario ?? existente.TipoUsuario;
            existente.NombreCompleto = contacto.NombreCompleto ?? existente.NombreCompleto;
            existente.ActualizadoEnUtc = ahoraUtc;
        }
    }

    public async Task<CorrelacionReferenciaNotificacion?> ObtenerReferenciaAsync(
        string tipoReferencia,
        Guid referenciaId,
        CancellationToken ct = default)
    {
        var tipo = tipoReferencia.Trim().ToUpperInvariant();
        var entidad = await _db.NotifCorrelacionReferencias
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TipoReferencia == tipo && x.ReferenciaId == referenciaId, ct);

        return entidad is null
            ? null
            : new CorrelacionReferenciaNotificacion(
                entidad.TipoReferencia,
                entidad.ReferenciaId,
                entidad.PostulanteId,
                entidad.ProgramaId,
                entidad.CicloId,
                entidad.EstadoActual);
    }

    public async Task UpsertReferenciaAsync(
        CorrelacionReferenciaNotificacion referencia,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        var tipo = referencia.TipoReferencia.Trim().ToUpperInvariant();
        var existente = await _db.NotifCorrelacionReferencias
            .FirstOrDefaultAsync(x => x.TipoReferencia == tipo && x.ReferenciaId == referencia.ReferenciaId, ct);

        if (existente is null)
        {
            await _db.NotifCorrelacionReferencias.AddAsync(new CorrelacionReferenciaNotificacionEntidad
            {
                TipoReferencia = tipo,
                ReferenciaId = referencia.ReferenciaId,
                PostulanteId = referencia.PostulanteId,
                ProgramaId = referencia.ProgramaId,
                CicloId = referencia.CicloId,
                EstadoActual = referencia.EstadoActual,
                ActualizadoEnUtc = ahoraUtc
            }, ct);
        }
        else
        {
            existente.PostulanteId = referencia.PostulanteId;
            existente.ProgramaId = referencia.ProgramaId;
            existente.CicloId = referencia.CicloId ?? existente.CicloId;
            existente.EstadoActual = referencia.EstadoActual ?? existente.EstadoActual;
            existente.ActualizadoEnUtc = ahoraUtc;
        }
    }

    public async Task<IReadOnlyList<Guid>> ListarCoordinadoresDeProgramaAsync(
        Guid programaId,
        CancellationToken ct = default) =>
        await _db.NotifCoordinadoresPrograma
            .AsNoTracking()
            .Where(x => x.ProgramaId == programaId)
            .Select(x => x.CoordinadorUsuarioId)
            .ToListAsync(ct);

    public async Task RegistrarCoordinadorDeProgramaAsync(
        Guid programaId,
        Guid coordinadorUsuarioId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        var existe = await _db.NotifCoordinadoresPrograma
            .AnyAsync(x => x.ProgramaId == programaId && x.CoordinadorUsuarioId == coordinadorUsuarioId, ct);

        if (!existe)
        {
            await _db.NotifCoordinadoresPrograma.AddAsync(new CoordinadorProgramaNotificacionEntidad
            {
                ProgramaId = programaId,
                CoordinadorUsuarioId = coordinadorUsuarioId,
                RegistradoEnUtc = ahoraUtc
            }, ct);
        }
    }

    public async Task<IReadOnlyList<CorrelacionReferenciaNotificacion>> ListarPostulacionesPorCicloAsync(
        Guid cicloId,
        Guid programaId,
        CancellationToken ct = default)
    {
        var lista = await _db.NotifCorrelacionReferencias
            .AsNoTracking()
            .Where(x => x.TipoReferencia == "POSTULACION" && x.CicloId == cicloId && x.ProgramaId == programaId)
            .ToListAsync(ct);

        return lista
            .Select(x => new CorrelacionReferenciaNotificacion(
                x.TipoReferencia,
                x.ReferenciaId,
                x.PostulanteId,
                x.ProgramaId,
                x.CicloId,
                x.EstadoActual))
            .ToArray();
    }
}

/// <summary>
/// Adaptador por defecto de <see cref="IConsultaVencimientosRecordatorios"/> en S6:
/// consulta exclusivamente la tabla local <c>notif_vencimientos_proyeccion</c> en <c>s6_comunicaciones</c>
/// sin acceder a schemas de S4 ni S5 (ADR-05, HU-30.1).
/// </summary>
public sealed class ConsultaVencimientosLocalAdapter : IConsultaVencimientosRecordatorios
{
    private readonly ComunicacionesDbContext _db;

    public ConsultaVencimientosLocalAdapter(ComunicacionesDbContext db) => _db = db;

    public async Task<IReadOnlyList<VencimientoRecordatorioDto>> ListarVencimientosActivosAsync(
        DateOnly fechaHoyUtc4,
        int maxAnticipacionDias,
        CancellationToken ct = default)
    {
        var fechaMaxima = fechaHoyUtc4.AddDays(Math.Max(1, maxAnticipacionDias));
        var lista = await _db.NotifVencimientosProyeccion
            .AsNoTracking()
            .Where(x => !x.Cumplido && x.FechaLimiteUtc4 > fechaHoyUtc4 && x.FechaLimiteUtc4 <= fechaMaxima)
            .ToListAsync(ct);

        var comite = await (from a in _db.Set<AsignacionComiteLocal>().AsNoTracking()
                            join c in _db.Set<CierreComiteLocal>().AsNoTracking() on a.CicloId equals c.Id
                            where a.Vigente && a.ProgramaId == c.ProgramaId &&
                                c.CierreRevision > fechaHoyUtc4 && c.CierreRevision <= fechaMaxima
                            select new { a.CicloId, a.EvaluadorId, c.ProgramaId, c.CodigoPeriodo, c.CierreRevision })
                            .Distinct().ToListAsync(ct);
        foreach (var caso in comite)
        {
            var nombre = await _db.ProyeccionAportes.Where(x => x.ProgramaId == caso.ProgramaId &&
                x.CodigoPeriodo == caso.CodigoPeriodo).Select(x => x.NombrePrograma).FirstOrDefaultAsync(ct);
            lista.Add(new VencimientoRecordatorioProyeccionEntidad
            {
                TipoPlazo = TipoPlazoRecordatorio.CIERRE_EVALUACION, SujetoId = caso.CicloId,
                DestinatarioId = caso.EvaluadorId, ProgramaId = caso.ProgramaId,
                NombrePlazo = $"Cierre de evaluación · {(string.IsNullOrWhiteSpace(nombre) ? caso.ProgramaId.ToString() : nombre)} {caso.CodigoPeriodo}",
                FechaLimiteUtc4 = caso.CierreRevision, EstadoCaso = "VIGENTE"
            });
        }
        return lista
            .Select(x => new VencimientoRecordatorioDto(
                x.TipoPlazo,
                x.SujetoId,
                x.DestinatarioId,
                x.ProgramaId,
                x.NombrePlazo,
                x.FechaLimiteUtc4,
                x.EstadoCaso,
                x.Cumplido))
            .ToArray();
    }
}
