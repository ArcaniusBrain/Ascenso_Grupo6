using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

public sealed class PlazoReporteRepositoryEfCore(SeguimientoDbContext db) : IPlazoReporteRepository
{
    public Task<PlazoReporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        db.PlazosReporte.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<PlazoReporte?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
        db.PlazosReporte.FirstOrDefaultAsync(p => p.ProgramaId == programaId && p.Periodo == periodo, ct);

    public async Task AgregarAsync(PlazoReporte plazo, CancellationToken ct = default) =>
        await db.PlazosReporte.AddAsync(plazo, ct);
}

/// <summary>Repositorio append-only: solo agrega y consulta (HU-24.2 Escenario 5).</summary>
public sealed class ReporteAcademicoRepositoryEfCore(SeguimientoDbContext db) : IReporteAcademicoRepository
{
    public Task<ReporteAcademico?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        db.ReportesAcademicos.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<ReporteAcademico>> ListarPorBecaAsync(Guid becaId, CancellationToken ct = default) =>
        await db.ReportesAcademicos.AsNoTracking().Where(r => r.BecaId == becaId).ToListAsync(ct);

    public Task<bool> ExisteDeApiAsync(Guid becaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
        db.ReportesAcademicos.AsNoTracking()
            .AnyAsync(r => r.BecaId == becaId && r.Periodo == periodo && r.Origen == OrigenReporte.API_UNIVERSIDAD, ct);

    public async Task AgregarAsync(ReporteAcademico reporte, CancellationToken ct = default) =>
        await db.ReportesAcademicos.AddAsync(reporte, ct);
}

/// <summary>
/// Adaptador de lectura de las referencias locales. Los filtros por propietario, universidad y programa se aplican
/// en la consulta SQL, no en memoria (Anexo A HU-24.1 y HU-24.2).
/// </summary>
public sealed class ReferenciasSeguimientoEfCore(SeguimientoDbContext db)
    : IConsultaBecasSeguimiento, IConsultaPeriodosRegistrados, IConsultaUniversidades, IConsultaPersonas, IConsultaReportesSeguimiento
{
    public async Task<ReferenciaBeca?> ObtenerAsync(Guid becaId, CancellationToken ct = default)
    {
        var beca = await db.ReferenciasBecas.AsNoTracking().FirstOrDefaultAsync(b => b.BecaId == becaId, ct);
        return beca is null ? null : Mapear(beca);
    }

    public async Task<IReadOnlyList<ReferenciaBeca>> ListarPorPropietarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        (await db.ReferenciasBecas.AsNoTracking().Where(b => b.PropietarioUsuarioId == usuarioId).ToListAsync(ct))
            .Select(Mapear).ToList();

    public async Task<IReadOnlyList<ReferenciaBeca>> ListarPorUniversidadAsync(Guid universidadId, CancellationToken ct = default) =>
        (await db.ReferenciasBecas.AsNoTracking().Where(b => b.UniversidadId == universidadId).ToListAsync(ct))
            .Select(Mapear).ToList();

    public async Task<IReadOnlyList<ReferenciaBeca>> ListarPorPersonaYUniversidadAsync(
        Guid postulanteId,
        Guid universidadId,
        CancellationToken ct = default) =>
        (await db.ReferenciasBecas.AsNoTracking()
            .Where(b => b.PostulanteId == postulanteId && b.UniversidadId == universidadId)
            .ToListAsync(ct))
            .Select(Mapear).ToList();

    public async Task<IReadOnlyList<string>> ListarAsync(CancellationToken ct = default) =>
        await db.ReferenciasPeriodos.AsNoTracking().Select(p => p.CodigoPeriodo).OrderBy(c => c).ToListAsync(ct);

    public Task<bool> EstaRegistradoAsync(string codigoPeriodo, CancellationToken ct = default)
    {
        var codigo = new CodigoPeriodo(codigoPeriodo).Valor;
        return db.ReferenciasPeriodos.AsNoTracking().AnyAsync(p => p.CodigoPeriodo == codigo, ct);
    }

    async Task<ReferenciaUniversidad?> IConsultaUniversidades.ObtenerAsync(Guid universidadId, CancellationToken ct)
    {
        var universidad = await db.ReferenciasUniversidades.AsNoTracking().FirstOrDefaultAsync(u => u.UniversidadId == universidadId, ct);
        return universidad is null
            ? null
            : new ReferenciaUniversidad(universidad.UniversidadId, universidad.Nombre, universidad.ViaDatosAcademicos);
    }

    async Task<IReadOnlyDictionary<Guid, string>> IConsultaUniversidades.ObtenerNombresAsync(
        IReadOnlyCollection<Guid> universidadIds,
        CancellationToken ct)
    {
        if (universidadIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.ReferenciasUniversidades.AsNoTracking()
            .Where(u => universidadIds.Contains(u.UniversidadId))
            .ToDictionaryAsync(u => u.UniversidadId, u => u.Nombre, ct);
    }

    async Task<IReadOnlyDictionary<Guid, string>> IConsultaPersonas.ObtenerNombresAsync(
        IReadOnlyCollection<Guid> postulanteIds,
        CancellationToken ct)
    {
        if (postulanteIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await db.ReferenciasPersonas.AsNoTracking()
            .Where(p => postulanteIds.Contains(p.PostulanteId))
            .ToDictionaryAsync(p => p.PostulanteId, p => p.NombreCompleto, ct);
    }

    public async Task<IReadOnlyList<ReporteTardio>> ListarTardiosAsync(
        IReadOnlyCollection<Guid> programaIds,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        if (programaIds.Count == 0)
        {
            return [];
        }

        var consulta =
            from r in db.ReportesAcademicos.AsNoTracking()
            join b in db.ReferenciasBecas.AsNoTracking() on r.BecaId equals b.BecaId
            where r.Tardio && programaIds.Contains(b.ProgramaId)
            select new { Reporte = r, Beca = b };

        if (codigoPeriodo is not null)
        {
            var periodo = new CodigoPeriodo(codigoPeriodo);
            consulta = consulta.Where(x => x.Reporte.Periodo == periodo);
        }

        var filas = await consulta.ToListAsync(ct);
        return filas
            .Select(x => new ReporteTardio(
                x.Reporte.Id,
                x.Reporte.BecaId,
                x.Beca.ProgramaId,
                x.Beca.PostulanteId,
                x.Reporte.Periodo.Valor,
                x.Reporte.EntregadoUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<ReporteMatriculaNoReconocida>> ListarMatriculaNoReconocidaAsync(
        IReadOnlyCollection<Guid>? programaIds,
        Guid? universidadId,
        Guid? programaId,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        // Sin ningún alcance no se devuelve nada (fail closed).
        if (universidadId is null && programaIds is not { Count: > 0 })
        {
            return [];
        }

        var consulta =
            from r in db.ReportesAcademicos.AsNoTracking()
            join b in db.ReferenciasBecas.AsNoTracking() on r.BecaId equals b.BecaId
            where r.Origen == OrigenReporte.API_UNIVERSIDAD && r.Matricula.Clasificacion == EstadoMatricula.NO_RECONOCIDO
            select new { Reporte = r, Beca = b };

        consulta = universidadId is { } universidad
            ? consulta.Where(x => x.Reporte.UniversidadOrigenId == universidad)
            : consulta.Where(x => programaIds!.Contains(x.Beca.ProgramaId));

        if (programaId is { } programa)
        {
            consulta = consulta.Where(x => x.Beca.ProgramaId == programa);
        }

        if (codigoPeriodo is not null)
        {
            var periodo = new CodigoPeriodo(codigoPeriodo);
            consulta = consulta.Where(x => x.Reporte.Periodo == periodo);
        }

        return (await consulta.ToListAsync(ct))
            .Select(x => new ReporteMatriculaNoReconocida(
                x.Reporte.Id,
                x.Reporte.BecaId,
                x.Beca.ProgramaId,
                x.Beca.PostulanteId,
                x.Reporte.Periodo.Valor,
                x.Reporte.Matricula.TextoOriginal,
                x.Reporte.EntregadoUtc))
            .ToList();
    }

    private static ReferenciaBeca Mapear(ReferenciaBecaSeguimiento b) =>
        new(b.BecaId, b.ProgramaId, b.UniversidadId, b.PostulanteId, b.PropietarioUsuarioId, b.CodigoPeriodo);
}

/// <summary>Repositorio de EvaluacionCumplimiento (DDD_v3.3 §12): una evaluación por reporte (HU-25.1 FA-5).</summary>
public sealed class EvaluacionCumplimientoRepositoryEfCore(SeguimientoDbContext db) : IEvaluacionCumplimientoRepository
{
    public Task<EvaluacionCumplimiento?> ObtenerPorReporteAsync(Guid reporteId, CancellationToken ct = default) =>
        db.EvaluacionesCumplimiento.AsNoTracking().FirstOrDefaultAsync(e => e.ReporteId == reporteId, ct);

    public Task<bool> ExisteParaReporteAsync(Guid reporteId, CancellationToken ct = default) =>
        db.EvaluacionesCumplimiento.AsNoTracking().AnyAsync(e => e.ReporteId == reporteId, ct);

    public async Task AgregarAsync(EvaluacionCumplimiento evaluacion, CancellationToken ct = default) =>
        await db.EvaluacionesCumplimiento.AddAsync(evaluacion, ct);

    public async Task<IReadOnlyList<EvaluacionCumplimiento>> ListarPorBecaAsync(Guid becaId, CancellationToken ct = default) =>
        await db.EvaluacionesCumplimiento.AsNoTracking().Where(e => e.BecaId == becaId).ToListAsync(ct);
}

/// <summary>
/// Lectura de las condiciones de permanencia proyectadas y de los reportes pendientes de evaluación. El filtro por
/// programas y el anti join con las evaluaciones se hacen en SQL (Anexo A HU-25.1; design.md §4).
/// </summary>
public sealed class ConsultaEvaluacionesSeguimientoEfCore(SeguimientoDbContext db)
    : IConsultaCondicionesPrograma, IConsultaEvaluacionesSeguimiento
{
    public async Task<CondicionesPermanenciaPrograma?> ObtenerAsync(Guid programaId, CancellationToken ct = default)
    {
        var fila = await db.ReferenciasCondicionesPrograma.AsNoTracking().FirstOrDefaultAsync(c => c.ProgramaId == programaId, ct);
        return fila is null
            ? null
            : CondicionesPermanenciaPrograma.Crear(
                fila.PromedioMinimo,
                fila.ExigeHorasServicio,
                fila.HorasServicio,
                fila.ReportesExigidos.Split(ReferenciaCondicionesPrograma.SeparadorReportes, StringSplitOptions.RemoveEmptyEntries));
    }

    public async Task<IReadOnlyList<ReportePendienteEvaluacion>> ListarPendientesAsync(
        IReadOnlyCollection<Guid> programaIds,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        if (programaIds.Count == 0)
        {
            return [];
        }

        var consulta =
            from r in db.ReportesAcademicos.AsNoTracking()
            join b in db.ReferenciasBecas.AsNoTracking() on r.BecaId equals b.BecaId
            where programaIds.Contains(b.ProgramaId)
                  && !db.EvaluacionesCumplimiento.Any(e => e.ReporteId == r.Id)
            select new { Reporte = r, Beca = b };

        if (codigoPeriodo is not null)
        {
            var periodo = new CodigoPeriodo(codigoPeriodo);
            consulta = consulta.Where(x => x.Reporte.Periodo == periodo);
        }

        var filas = await consulta.ToListAsync(ct);
        return filas
            .Select(x => new ReportePendienteEvaluacion(
                x.Reporte.Id,
                x.Reporte.BecaId,
                x.Beca.ProgramaId,
                x.Beca.PostulanteId,
                x.Reporte.Periodo.Valor,
                x.Reporte.Origen,
                x.Reporte.Tardio,
                x.Reporte.EntregadoUtc))
            .ToList();
    }
}

/// <summary>
/// Confirma el agregado nuevo, su RegistroDecision y su Outbox en una transacción (UnidadAtomicaDecisiones, ADR-12).
/// </summary>
public sealed class UnidadTrabajoSeguimientoEfCore(SeguimientoDbContext db) : IUnidadTrabajoSeguimiento
{
    public const string Productor = "S5";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default)
    {
        var reporteEvaluado = db.ChangeTracker.Entries<EvaluacionCumplimiento>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => (Guid?)e.Entity.ReporteId)
            .FirstOrDefault();
        var reporteApi = db.ChangeTracker.Entries<ReporteAcademico>()
            .Where(e => e.State == EntityState.Added && e.Entity.Origen == OrigenReporte.API_UNIVERSIDAD)
            .Select(e => e.Entity)
            .FirstOrDefault();

        try
        {
            await UnidadAtomicaDecisiones.ConfirmarAsync(
                db,
                _ => Task.FromResult(registro),
                eventos.Select(CrearMensaje).ToList(),
                ct);
        }
        catch (ExcepcionPersistenciaDecision ex) when (reporteEvaluado is not null
            && ex.CausaTecnica is DbUpdateException and not DbUpdateConcurrencyException)
        {
            // Índice único por reporte: otra sesión registró la evaluación entre la comprobación y la escritura
            // (HU-25.1 FA-5, design.md §7). Cualquier otro fallo de persistencia se propaga sin cambios.
            if (await db.EvaluacionesCumplimiento.AsNoTracking().AnyAsync(e => e.ReporteId == reporteEvaluado.Value, ct))
            {
                throw new ExcepcionEvaluacionDuplicada(ex);
            }

            throw;
        }
        catch (DbUpdateConcurrencyException) when (reporteApi is not null)
        {
            // Otro proceso resolvió la misma fila del envío.
            throw new ExcepcionReporteApiDuplicado();
        }
        catch (ExcepcionPersistenciaDecision ex) when (reporteApi is not null && ex.CausaTecnica is DbUpdateException)
        {
            // Índice único parcial: otro proceso registró por API la misma beca y periodo (HU-24.3 FA-5).
            if (await db.ReportesAcademicos.AsNoTracking().AnyAsync(
                r => r.BecaId == reporteApi.BecaId
                    && r.Periodo == reporteApi.Periodo
                    && r.Origen == OrigenReporte.API_UNIVERSIDAD,
                ct))
            {
                throw new ExcepcionReporteApiDuplicado();
            }

            throw;
        }
    }

    public async Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        var agregaPlazo = db.ChangeTracker.Entries<PlazoReporte>().Any(e => e.State == EntityState.Added);
        var lote = db.ChangeTracker.Entries<LoteReportes>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .FirstOrDefault();
        var cambiaCodigo = db.ChangeTracker.Entries<CodigoEstudianteAsignado>()
            .Any(e => e.State is EntityState.Added or EntityState.Modified);
        var cierraFila = db.ChangeTracker.Entries<FilaLoteReportes>().Any(e => e.State == EntityState.Modified);
        var transaccionPropia = db.Database.IsRelational() && db.Database.CurrentTransaction is null;
        await using var transaccion = transaccionPropia ? await db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            db.OutboxMessages.AddRange(eventos.Select(CrearMensaje));
            await db.SaveChangesAsync(ct);

            if (transaccion is not null)
            {
                await transaccion.CommitAsync(ct);
            }
        }
        catch (DbUpdateException ex) when (agregaPlazo && ex is not DbUpdateConcurrencyException)
        {
            // Índice único (programa, periodo): otro coordinador registró el mismo plazo al mismo tiempo.
            if (transaccion is not null)
            {
                await transaccion.RollbackAsync(ct);
            }

            db.ChangeTracker.Clear();
            throw new ExcepcionPlazoDuplicado(ex);
        }
        catch (Exception ex)
        {
            if (transaccion is not null)
            {
                await transaccion.RollbackAsync(ct);
            }

            db.ChangeTracker.Clear();

            if (cierraFila && ex is DbUpdateConcurrencyException)
            {
                // Otro proceso resolvió la misma fila del envío: se vuelve a leer (HU-24.3).
                throw new ExcepcionReporteApiDuplicado();
            }

            if (ex is DbUpdateException and not DbUpdateConcurrencyException)
            {
                // Índices únicos: otra solicitud guardó el mismo envío o el mismo código al mismo tiempo.
                if (lote is not null && await db.LotesReportes.AsNoTracking()
                    .AnyAsync(l => l.UniversidadId == lote.UniversidadId && l.LoteId == lote.LoteId, ct))
                {
                    throw new ExcepcionLoteDuplicado();
                }

                if (cambiaCodigo)
                {
                    throw new ExcepcionCodigoEnUso();
                }
            }

            throw;
        }
    }

    /// <summary>Envuelve el evento en el sobre común de <c>Ascenso.Contracts</c> (contracts/EVENTOS_E_INTERFACES.md).</summary>
    public static OutboxMessage CrearMensaje(EventoIntegracionSaliente evento)
    {
        var eventId = Guid.NewGuid();
        var sobre = new IntegrationEventEnvelope<object>(
            eventId,
            evento.EventType,
            evento.SchemaVersion,
            evento.AggregateId,
            evento.OccurredAtUtc,
            Productor,
            evento.CorrelationId,
            evento.CorrelationId,
            evento.Payload);

        return OutboxMessage.Crear(
            eventId,
            evento.EventType,
            evento.SchemaVersion,
            JsonSerializer.Serialize(sobre, JsonOptions),
            evento.CorrelationId,
            evento.CorrelationId,
            evento.OccurredAtUtc);
    }
}
