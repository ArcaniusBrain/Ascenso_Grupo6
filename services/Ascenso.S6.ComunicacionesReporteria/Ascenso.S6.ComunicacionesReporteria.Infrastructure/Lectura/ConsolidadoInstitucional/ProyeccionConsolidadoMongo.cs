using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;

/// <summary>
/// Adaptador MongoDB del modelo de lectura del consolidado institucional (ADR-07, DDD D-14, design D2).
/// Solo lee los hechos que escribe <c>ProyectorConsolidadoInstitucional</c>; no decide reglas de cupo,
/// presupuesto ni doble beneficio.
/// </summary>
public sealed class ProyeccionConsolidadoMongo : IProyeccionConsolidadoInstitucional, IRepositorioSolicitudesInstitucionales
{
    private readonly ColeccionesConsolidado _colecciones;

    public ProyeccionConsolidadoMongo(ColeccionesConsolidado colecciones) => _colecciones = colecciones;

    public async Task<bool> ExistePeriodoAsync(string codigoPeriodo, CancellationToken ct = default)
    {
        var clave = ClavePeriodo(codigoPeriodo);
        return clave is not null
            && await _colecciones.PeriodosCol.Find(p => p.Codigo == clave).AnyAsync(ct);
    }

    public async Task<DatosConsolidado> CargarHechosAsync(CriterioDesglose criterio, CancellationToken ct = default)
    {
        var periodos = await _colecciones.PeriodosCol.Find(FilterDefinition<PeriodoDocumento>.Empty).ToListAsync(ct);
        var becas = await _colecciones.BecasCol.Find(FilterDefinition<BecaDocumento>.Empty).ToListAsync(ct);

        var filtroPostulaciones = FiltroPostulaciones(criterio, becas);
        var postulaciones = await _colecciones.PostulacionesCol.Find(filtroPostulaciones).ToListAsync(ct);

        List<PagoDocumento> pagos = [];
        List<AporteDocumento> aportes = [];
        if (criterio.Tipo is TipoDesglose.NINGUNO or TipoDesglose.PERIODO)
        {
            var periodo = criterio.Tipo == TipoDesglose.PERIODO ? ClavePeriodo(criterio.Valor!) : null;
            pagos = await _colecciones.PagosCol
                .Find(periodo is null ? FilterDefinition<PagoDocumento>.Empty : Builders<PagoDocumento>.Filter.Eq(p => p.CodigoPeriodo, periodo))
                .ToListAsync(ct);
            aportes = await _colecciones.AportesCol
                .Find(periodo is null ? FilterDefinition<AporteDocumento>.Empty : Builders<AporteDocumento>.Filter.Eq(a => a.CodigoPeriodo, periodo))
                .ToListAsync(ct);
        }

        return new DatosConsolidado(
            postulaciones.Select(MapeoConsolidado.AHecho).ToList(),
            becas.Select(MapeoConsolidado.AHecho).ToList(),
            pagos.Select(MapeoConsolidado.AHecho).ToList(),
            aportes.Select(MapeoConsolidado.AHecho).ToList(),
            PeriodosConsolidado.PeriodoActual(periodos));
    }

    public async Task<SolicitudReporteInstitucional?> ObtenerAsync(Guid solicitudId, CancellationToken ct = default)
    {
        var id = solicitudId.ToString();
        var documento = await _colecciones.SolicitudesCol.Find(s => s.Id == id).FirstOrDefaultAsync(ct);
        return documento is null ? null : MapeoConsolidado.ASolicitud(documento);
    }

    public Task GuardarAsync(SolicitudReporteInstitucional solicitud, CancellationToken ct = default)
    {
        var documento = MapeoConsolidado.ADocumento(solicitud);
        return _colecciones.SolicitudesCol.ReplaceOneAsync(
            s => s.Id == documento.Id,
            documento,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public async Task<IReadOnlyList<Guid>> ListarPreparandoAsync(CancellationToken ct = default)
    {
        var preparando = EstadoSolicitudInstitucional.PREPARANDO.ToString();
        var ids = await _colecciones.SolicitudesCol
            .Find(s => s.Estado == preparando)
            .Project(s => s.Id)
            .ToListAsync(ct);
        return ids.Select(Guid.Parse).ToList();
    }

    private static FilterDefinition<PostulacionDocumento> FiltroPostulaciones(CriterioDesglose criterio, IEnumerable<BecaDocumento> becas)
    {
        var f = Builders<PostulacionDocumento>.Filter;
        var enlazadas = becas.Where(b => b.PostulacionId is not null).Select(b => b.PostulacionId!).ToList();

        return criterio.Tipo switch
        {
            TipoDesglose.PERIODO => f.Eq(p => p.CodigoPeriodo, ClavePeriodo(criterio.Valor!)),
            // Las postulaciones enlazadas a becas se cargan para ubicar cada beca en su universidad o carrera (design D7).
            TipoDesglose.UNIVERSIDAD => f.Or(f.Eq(p => p.UniversidadId, criterio.Valor), f.In(p => p.PostulacionId, enlazadas)),
            TipoDesglose.CARRERA => f.Or(f.Eq(p => p.CarreraNormalizada, NormalizadorCarrera.Normalizar(criterio.Valor)), f.In(p => p.PostulacionId, enlazadas)),
            _ => FilterDefinition<PostulacionDocumento>.Empty
        };
    }

    internal static string? ClavePeriodo(string? codigo) =>
        CodigoPeriodoComparable.TryCrear(codigo, out var periodo) ? periodo!.Valor : null;
}

/// <summary>Reglas de periodo del modelo de lectura (design D4).</summary>
public static class PeriodosConsolidado
{
    /// <summary>Periodo marcado como actual más recientemente.</summary>
    public static string? PeriodoActual(IEnumerable<PeriodoDocumento> periodos) =>
        periodos
            .Where(p => p.MarcadoActualDesdeUtc.Count > 0)
            .OrderByDescending(p => p.MarcadoActualDesdeUtc.Max())
            .Select(p => p.Codigo)
            .FirstOrDefault();

    /// <summary>
    /// Periodo que S6 tenía como actual en un instante: respaldo para mensajes sin <c>CodigoPeriodo</c>.
    /// </summary>
    public static string? PeriodoActualEn(IEnumerable<PeriodoDocumento> periodos, DateTime instanteUtc) =>
        periodos
            .SelectMany(p => p.MarcadoActualDesdeUtc.Where(d => d <= instanteUtc).Select(d => (p.Codigo, Desde: d)))
            .OrderByDescending(x => x.Desde)
            .Select(x => x.Codigo)
            .FirstOrDefault();
}

/// <summary>Conversión entre documentos MongoDB y modelos de dominio o de aplicación.</summary>
public static class MapeoConsolidado
{
    public static HechoPostulacion AHecho(PostulacionDocumento d) => new(
        Guid.Parse(d.PostulacionId),
        Guid.Parse(d.PostulanteId),
        Guid.Parse(d.ProgramaId),
        d.CodigoPeriodo,
        Guid.Parse(d.UniversidadId),
        d.Carrera,
        new DateTimeOffset(DateTime.SpecifyKind(d.RecibidaEnUtc, DateTimeKind.Utc)));

    public static HechoBeca AHecho(BecaDocumento d) => new(
        Guid.Parse(d.BecaId),
        Guid.TryParse(d.PostulanteId, out var postulante) ? postulante : Guid.Empty,
        Guid.TryParse(d.ProgramaId, out var programa) ? programa : Guid.Empty,
        Guid.TryParse(d.PostulacionId, out var postulacion) ? postulacion : null,
        Guid.TryParse(d.UniversidadIdBeca, out var universidad) ? universidad : null,
        d.Transiciones
            .Where(t => Enum.TryParse<EstadoBecaProyectado>(t.Estado, out _))
            .Select(t => new TransicionBeca(
                t.CodigoPeriodo,
                Enum.Parse<EstadoBecaProyectado>(t.Estado),
                new DateTimeOffset(DateTime.SpecifyKind(t.OcurridoEnUtc, DateTimeKind.Utc)),
                Guid.TryParse(t.EventId, out var evento) ? evento : Guid.Empty)));

    public static HechoPago AHecho(PagoDocumento d) => new(
        Guid.Parse(d.PagoId),
        Guid.TryParse(d.BecaId, out var beca) ? beca : Guid.Empty,
        Guid.TryParse(d.ProgramaId, out var programa) ? programa : null,
        d.CodigoPeriodo,
        d.Monto,
        d.Moneda,
        d.Confirmado,
        d.Incidencia);

    public static HechoAporte AHecho(AporteDocumento d) =>
        new(Guid.Parse(d.AporteId), Guid.Parse(d.ProgramaId), d.CodigoPeriodo, d.Monto, d.Moneda);

    public static SolicitudInstitucionalDocumento ADocumento(SolicitudReporteInstitucional s) => new()
    {
        Id = s.Id.ToString(),
        Desglose = s.TipoDesglose.ToString(),
        ValorDesglose = s.ValorDesglose,
        SolicitadoPorUsuarioId = s.SolicitadoPorUsuarioId.ToString(),
        Estado = s.Estado.ToString(),
        MensajeEstado = s.MensajeEstado,
        SolicitadoEnUtc = s.SolicitadoEnUtc.UtcDateTime,
        CompletadoEnUtc = s.CompletadoEnUtc?.UtcDateTime,
        TotalPostulantes = s.Cifras?.TotalPostulantes,
        BecariosActivos = s.Cifras?.BecariosActivos,
        PresupuestoGestionado = s.Cifras?.PresupuestoGestionado?.Select(m => new MontoDocumento { Moneda = m.Moneda, Monto = m.Monto }).ToList(),
        PresupuestoDesembolsado = s.Cifras?.PresupuestoDesembolsado?.Select(m => new MontoDocumento { Moneda = m.Moneda, Monto = m.Monto }).ToList(),
        MensajeSinDatos = s.Cifras?.MensajeSinDatos,
        MotivoSinDesgloseMonetario = s.Cifras?.MotivoSinDesgloseMonetario,
        ActualizadoEnUtc = s.Cifras?.ActualizadoEnUtc.UtcDateTime
    };

    public static SolicitudReporteInstitucional ASolicitud(SolicitudInstitucionalDocumento d)
    {
        CifrasConsolidado? cifras = null;
        if (d.TotalPostulantes is not null && d.BecariosActivos is not null && d.ActualizadoEnUtc is not null)
        {
            cifras = new CifrasConsolidado(
                d.TotalPostulantes.Value,
                d.BecariosActivos.Value,
                d.PresupuestoGestionado?.Select(m => new MontoPorMoneda(m.Moneda, m.Monto)).ToList(),
                d.PresupuestoDesembolsado?.Select(m => new MontoPorMoneda(m.Moneda, m.Monto)).ToList(),
                d.MensajeSinDatos,
                d.MotivoSinDesgloseMonetario,
                Utc(d.ActualizadoEnUtc.Value));
        }

        return new SolicitudReporteInstitucional(
            Guid.Parse(d.Id),
            Enum.Parse<TipoDesglose>(d.Desglose),
            d.ValorDesglose,
            Guid.Parse(d.SolicitadoPorUsuarioId),
            Enum.Parse<EstadoSolicitudInstitucional>(d.Estado),
            d.MensajeEstado,
            Utc(d.SolicitadoEnUtc),
            d.CompletadoEnUtc is null ? null : Utc(d.CompletadoEnUtc.Value),
            cifras);
    }

    private static DateTimeOffset Utc(DateTime fecha) => new(DateTime.SpecifyKind(fecha, DateTimeKind.Utc));
}
