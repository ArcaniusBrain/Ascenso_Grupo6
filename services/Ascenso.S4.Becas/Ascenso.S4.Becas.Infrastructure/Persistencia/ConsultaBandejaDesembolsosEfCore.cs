using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Bandejas de Finanzas leídas del schema propio de S4 con <c>AsNoTracking</c>, sin cargar agregados (ADR-05;
/// mostrar-desembolsos-pagos D2). Los nombres salen de las proyecciones locales de persona, programa y universidad.
/// </summary>
public sealed class ConsultaBandejaDesembolsosEfCore(BecaDbContext db) : IConsultaBandejaDesembolsos
{
    public async Task<IReadOnlyList<DesembolsoBandejaDto>> ListarDesembolsosAsync(
        FiltroBandejaDesembolsos filtro,
        CancellationToken ct = default)
    {
        var consulta =
            from d in db.Desembolsos.AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(d, "beca_id") equals b.Id
            where d.FechaPrevista >= filtro.Desde && d.FechaPrevista <= filtro.Hasta
            select new { Desembolso = d, Beca = b };

        if (filtro.Programas is { } programas)
        {
            consulta = consulta.Where(x => programas.Contains(x.Beca.ProgramaId));
        }

        if (filtro.ProgramaId is { } programaId)
        {
            consulta = consulta.Where(x => x.Beca.ProgramaId == programaId);
        }

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(x => x.Desembolso.Estado == estado);
        }

        var filas = await consulta
            .Select(x => new
            {
                x.Desembolso,
                BecaId = x.Beca.Id,
                x.Beca.ProgramaId,
                x.Beca.PostulanteId,
                x.Beca.UniversidadId,
                EstadoBeca = x.Beca.Estado
            })
            .ToListAsync(ct);

        if (filas.Count == 0)
        {
            return [];
        }

        var desembolsoIds = filas.Select(f => f.Desembolso.Id).ToArray();
        var pagos = (await db.Pagos
                .AsNoTracking()
                .Where(p => desembolsoIds.Contains(EF.Property<Guid>(p, "desembolso_id")))
                .Select(p => new { DesembolsoId = EF.Property<Guid>(p, "desembolso_id"), Pago = p })
                .ToListAsync(ct))
            .ToLookup(x => x.DesembolsoId, x => x.Pago);

        var nombres = await CargarNombresAsync(
            filas.Select(f => f.PostulanteId),
            filas.Select(f => f.ProgramaId),
            filas.Select(f => f.UniversidadId),
            ct);

        return filas
            .Select(f =>
            {
                var d = f.Desembolso;
                var becario = nombres.Persona(f.PostulanteId);
                var destinatarioNombre = d.Destinatario == DestinatarioDesembolso.Universidad
                    ? nombres.Universidad(f.UniversidadId) ?? "Universidad"
                    : becario;
                var pagosDesembolso = pagos[d.Id];
                var pendiente = pagosDesembolso.FirstOrDefault(p => p.Estado == EstadoPago.Registrado);
                var incidencia = d.Estado == EstadoDesembolso.ConIncidencia
                    ? pagosDesembolso
                        .Where(p => p.TipoIncidencia is not null)
                        .OrderBy(p => p.IncidenciaRegistradaEnUtc)
                        .LastOrDefault()?.TipoIncidencia?.ToString()
                    : null;

                return new DesembolsoBandejaDto(
                    d.Id,
                    f.BecaId,
                    f.ProgramaId,
                    nombres.Programa(f.ProgramaId),
                    becario,
                    d.Periodo.Valor,
                    d.FechaPrevista,
                    d.Monto.Cantidad,
                    d.Monto.Moneda,
                    d.Destinatario.ToString(),
                    destinatarioNombre,
                    d.Estado.ToString(),
                    f.EstadoBeca.ToString(),
                    incidencia,
                    pendiente is null
                        ? null
                        : new PagoPendienteBandejaDto(
                            pendiente.Id,
                            pendiente.Fecha,
                            pendiente.Monto.Cantidad,
                            pendiente.Monto.Moneda,
                            pendiente.Metodo));
            })
            .OrderBy(x => x.FechaPrevista)
            .ThenBy(x => x.BecarioNombre, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.DesembolsoId)
            .ToList();
    }

    public async Task<IReadOnlyList<CalendarioBecaResumenDto>> ListarCalendariosAsync(
        FiltroCalendariosFinanzas filtro,
        CancellationToken ct = default)
    {
        var periodo = new CodigoPeriodo(filtro.CodigoPeriodo);

        var consulta =
            from t in db.TramosBeca.AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(t, "beca_id") equals b.Id
            where t.Periodo == periodo
            select new { Tramo = t, Beca = b };

        if (filtro.Programas is { } programas)
        {
            consulta = consulta.Where(x => programas.Contains(x.Beca.ProgramaId));
        }

        if (filtro.ProgramaId is { } programaId)
        {
            consulta = consulta.Where(x => x.Beca.ProgramaId == programaId);
        }

        var filas = await consulta
            .Select(x => new
            {
                BecaId = x.Beca.Id,
                x.Beca.ProgramaId,
                x.Beca.PostulanteId,
                EstadoBeca = x.Beca.Estado,
                MontoAprobado = x.Tramo.MontoAprobado.Cantidad,
                Moneda = x.Tramo.MontoAprobado.Moneda
            })
            .ToListAsync(ct);

        if (filas.Count == 0)
        {
            return [];
        }

        var becaIds = filas.Select(f => f.BecaId).Distinct().ToArray();

        // Igual que TramoCalendarioDto: lo programado del periodo sin contar los desembolsos cancelados. La suma se
        // hace en memoria porque no todos los proveedores suman decimales en el servidor.
        var programado = (await db.Desembolsos
                .AsNoTracking()
                .Where(d => becaIds.Contains(EF.Property<Guid>(d, "beca_id")) &&
                            d.Periodo == periodo &&
                            d.Estado != EstadoDesembolso.Cancelado)
                .Select(d => new { BecaId = EF.Property<Guid>(d, "beca_id"), d.Monto.Cantidad })
                .ToListAsync(ct))
            .GroupBy(x => x.BecaId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Cantidad));

        var nombres = await CargarNombresAsync(
            filas.Select(f => f.PostulanteId),
            filas.Select(f => f.ProgramaId),
            [],
            ct);

        return filas
            .Select(f => new CalendarioBecaResumenDto(
                f.BecaId,
                f.ProgramaId,
                nombres.Programa(f.ProgramaId),
                nombres.Persona(f.PostulanteId),
                f.EstadoBeca.ToString(),
                periodo.Valor,
                f.MontoAprobado,
                programado.GetValueOrDefault(f.BecaId),
                f.Moneda))
            .Where(x => !filtro.SoloIncompletos ||
                        (x.EstadoBeca == nameof(EstadoBeca.Activa) && x.TotalProgramado < x.MontoAprobado))
            .OrderBy(x => x.ProgramaNombre, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.BecarioNombre, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(x => x.BecaId)
            .ToList();
    }

    private async Task<NombresReferencia> CargarNombresAsync(
        IEnumerable<Guid> personas,
        IEnumerable<Guid> programas,
        IEnumerable<Guid?> universidades,
        CancellationToken ct)
    {
        var personaIds = personas.Distinct().ToArray();
        var programaIds = programas.Distinct().ToArray();
        var universidadIds = universidades.OfType<Guid>().Where(id => id != Guid.Empty).Distinct().ToArray();

        var nombresPersonas = await db.ReferenciasPersonas
            .AsNoTracking()
            .Where(p => personaIds.Contains(p.PersonaId))
            .ToDictionaryAsync(p => p.PersonaId, p => p.NombreCompleto, ct);

        var nombresProgramas = await db.ReferenciasProgramas
            .AsNoTracking()
            .Where(p => programaIds.Contains(p.ProgramaId))
            .ToDictionaryAsync(p => p.ProgramaId, p => p.Nombre, ct);

        var nombresUniversidades = universidadIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.ReferenciasUniversidades
                .AsNoTracking()
                .Where(u => universidadIds.Contains(u.UniversidadId))
                .ToDictionaryAsync(u => u.UniversidadId, u => u.Nombre, ct);

        return new NombresReferencia(nombresPersonas, nombresProgramas, nombresUniversidades);
    }

    private sealed record NombresReferencia(
        IReadOnlyDictionary<Guid, string> Personas,
        IReadOnlyDictionary<Guid, string> Programas,
        IReadOnlyDictionary<Guid, string> Universidades)
    {
        public string Persona(Guid id) =>
            Personas.TryGetValue(id, out var nombre) && !string.IsNullOrWhiteSpace(nombre) ? nombre : "Becario";

        public string Programa(Guid id) =>
            Programas.TryGetValue(id, out var nombre) && !string.IsNullOrWhiteSpace(nombre) ? nombre : "Programa";

        public string? Universidad(Guid? id) =>
            id is { } valor && Universidades.TryGetValue(valor, out var nombre) && !string.IsNullOrWhiteSpace(nombre)
                ? nombre
                : null;
    }
}
