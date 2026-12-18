using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.UnitTests;

/// <summary>Escenario común de pruebas: Becas Ingeniería, Universidad del Norte y del Sur, Pedro y Lucía.</summary>
internal static class Escenario
{
    public static readonly Guid BecasIngenieria = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid BecasArte = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    public static readonly Guid UniversidadNorte = Guid.Parse("dddddddd-0000-0000-0000-000000000001");
    public static readonly Guid UniversidadSur = Guid.Parse("dddddddd-0000-0000-0000-000000000002");

    public static readonly Guid UsuarioPedro = Guid.Parse("cccccccc-0000-0000-0000-000000000001");
    public static readonly Guid UsuarioLucia = Guid.Parse("cccccccc-0000-0000-0000-000000000002");
    public static readonly Guid EnlaceNorteA = Guid.Parse("cccccccc-0000-0000-0000-0000000000a1");
    public static readonly Guid EnlaceSur = Guid.Parse("cccccccc-0000-0000-0000-0000000000b1");
    public static readonly Guid Coordinador = Guid.Parse("cccccccc-0000-0000-0000-0000000000c1");

    /// <summary>Beca de Pedro: Becas Ingeniería, Universidad del Sur.</summary>
    public static readonly ReferenciaBeca BecaPedro = new(
        Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001"), BecasIngenieria, UniversidadSur, UsuarioPedro, UsuarioPedro, "2026-2");

    /// <summary>Beca de Lucía: Becas Ingeniería, Universidad del Norte.</summary>
    public static readonly ReferenciaBeca BecaLucia = new(
        Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002"), BecasIngenieria, UniversidadNorte, UsuarioLucia, UsuarioLucia, "2026-2");

    public static ActorActual Pedro() => new(UsuarioPedro, "BECARIO");
    public static ActorActual Lucia() => new(UsuarioLucia, "BECARIO");
    public static ActorActual EnlaceNorte(Guid? usuario = null) => new(usuario ?? EnlaceNorteA, "ENLACE_UNIVERSIDAD", UniversidadId: UniversidadNorte);
    public static ActorActual EnlaceDelSur() => new(EnlaceSur, "ENLACE_UNIVERSIDAD", UniversidadId: UniversidadSur);
    public static ActorActual CoordinadorIngenieria() => new(Coordinador, "COORDINADOR", [BecasIngenieria]);

    public static DateTimeOffset Caracas(int anio, int mes, int dia, int hora, int minuto = 0) =>
        new(anio, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-4));
}

internal sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
{
    public DateTimeOffset Ahora { get; set; } = ahora;
    public DateTimeOffset AhoraUtc => Ahora.ToUniversalTime();
    public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(Ahora);
    public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
}

internal sealed class ReferenciasEnMemoria : IConsultaBecasSeguimiento, IConsultaPeriodosRegistrados, IConsultaUniversidades, IConsultaPersonas
{
    public List<ReferenciaBeca> Becas { get; } = [Escenario.BecaPedro, Escenario.BecaLucia];
    public HashSet<string> Periodos { get; } = ["2026-1", "2026-2"];
    public Dictionary<Guid, ReferenciaUniversidad> Universidades { get; } = new()
    {
        [Escenario.UniversidadNorte] = new(Escenario.UniversidadNorte, "Universidad del Norte", "MANUAL"),
        [Escenario.UniversidadSur] = new(Escenario.UniversidadSur, "Universidad del Sur", "API")
    };
    public Dictionary<Guid, string> Personas { get; } = new()
    {
        [Escenario.UsuarioPedro] = "Pedro Gómez",
        [Escenario.UsuarioLucia] = "Lucía Pérez"
    };

    public Task<ReferenciaBeca?> ObtenerAsync(Guid becaId, CancellationToken ct = default) =>
        Task.FromResult(Becas.SingleOrDefault(b => b.BecaId == becaId));

    public Task<IReadOnlyList<ReferenciaBeca>> ListarPorPropietarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReferenciaBeca>>(Becas.Where(b => b.PropietarioUsuarioId == usuarioId).ToList());

    public Task<IReadOnlyList<ReferenciaBeca>> ListarPorUniversidadAsync(Guid universidadId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReferenciaBeca>>(Becas.Where(b => b.UniversidadId == universidadId).ToList());

    public Task<IReadOnlyList<string>> ListarAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(Periodos.Order().ToList());

    public Task<bool> EstaRegistradoAsync(string codigoPeriodo, CancellationToken ct = default) =>
        Task.FromResult(Periodos.Contains(codigoPeriodo));

    Task<ReferenciaUniversidad?> IConsultaUniversidades.ObtenerAsync(Guid universidadId, CancellationToken ct) =>
        Task.FromResult(Universidades.GetValueOrDefault(universidadId));

    Task<IReadOnlyDictionary<Guid, string>> IConsultaUniversidades.ObtenerNombresAsync(IReadOnlyCollection<Guid> universidadIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            Universidades.Where(u => universidadIds.Contains(u.Key)).ToDictionary(u => u.Key, u => u.Value.Nombre));

    Task<IReadOnlyDictionary<Guid, string>> IConsultaPersonas.ObtenerNombresAsync(IReadOnlyCollection<Guid> postulanteIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            Personas.Where(p => postulanteIds.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value));
}

internal sealed class RepositoriosEnMemoria(ReferenciasEnMemoria referencias)
    : IPlazoReporteRepository, IReporteAcademicoRepository, IConsultaReportesSeguimiento
{
    public List<PlazoReporte> Plazos { get; } = [];
    public List<ReporteAcademico> Reportes { get; } = [];

    public Task<PlazoReporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Plazos.SingleOrDefault(p => p.Id == id));

    public Task<PlazoReporte?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
        Task.FromResult(Plazos.SingleOrDefault(p => p.ProgramaId == programaId && p.Periodo == periodo));

    public Task AgregarAsync(PlazoReporte plazo, CancellationToken ct = default)
    {
        Plazos.Add(plazo);
        return Task.CompletedTask;
    }

    Task<ReporteAcademico?> IReporteAcademicoRepository.ObtenerPorIdAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Reportes.SingleOrDefault(r => r.Id == id));

    public Task<IReadOnlyList<ReporteAcademico>> ListarPorBecaAsync(Guid becaId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReporteAcademico>>(Reportes.Where(r => r.BecaId == becaId).ToList());

    public Task AgregarAsync(ReporteAcademico reporte, CancellationToken ct = default)
    {
        Reportes.Add(reporte);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ReporteTardio>> ListarTardiosAsync(
        IReadOnlyCollection<Guid> programaIds,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        var resultado =
            from r in Reportes
            join b in referencias.Becas on r.BecaId equals b.BecaId
            where r.Tardio && programaIds.Contains(b.ProgramaId) && (codigoPeriodo == null || r.Periodo.Valor == codigoPeriodo)
            select new ReporteTardio(r.Id, r.BecaId, b.ProgramaId, b.PostulanteId, r.Periodo.Valor, r.EntregadoUtc);

        return Task.FromResult<IReadOnlyList<ReporteTardio>>(resultado.ToList());
    }
}

internal sealed class UnidadTrabajoEnMemoria : IUnidadTrabajoSeguimiento
{
    public List<RegistroDecision> Decisiones { get; } = [];
    public List<EventoIntegracionSaliente> Eventos { get; } = [];
    public int Confirmaciones { get; private set; }

    public Task ConfirmarDecisionAsync(RegistroDecision registro, IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        Decisiones.Add(registro);
        Eventos.AddRange(eventos);
        Confirmaciones++;
        return Task.CompletedTask;
    }

    public Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        Eventos.AddRange(eventos);
        Confirmaciones++;
        return Task.CompletedTask;
    }
}

/// <summary>Condiciones de permanencia, evaluaciones y pendientes en memoria (RF-25, HU-25.1).</summary>
internal sealed class EvaluacionesEnMemoria(ReferenciasEnMemoria referencias, RepositoriosEnMemoria repositorios)
    : IConsultaCondicionesPrograma, IEvaluacionCumplimientoRepository, IConsultaEvaluacionesSeguimiento
{
    public Dictionary<Guid, CondicionesPermanenciaPrograma> Condiciones { get; } = new()
    {
        [Escenario.BecasIngenieria] = CondicionesPermanenciaPrograma.Crear(14m, false, null, [])
    };

    public List<EvaluacionCumplimiento> Evaluaciones { get; } = [];

    /// <summary>Simula que otra sesión ganó la carrera entre la comprobación y la escritura (índice único).</summary>
    public bool SimularCarreraEnExiste { get; set; }

    public Task<CondicionesPermanenciaPrograma?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
        Task.FromResult(Condiciones.GetValueOrDefault(programaId));

    public Task<EvaluacionCumplimiento?> ObtenerPorReporteAsync(Guid reporteId, CancellationToken ct = default) =>
        Task.FromResult(Evaluaciones.SingleOrDefault(e => e.ReporteId == reporteId));

    public Task<bool> ExisteParaReporteAsync(Guid reporteId, CancellationToken ct = default) =>
        Task.FromResult(!SimularCarreraEnExiste && Evaluaciones.Any(e => e.ReporteId == reporteId));

    public Task AgregarAsync(EvaluacionCumplimiento evaluacion, CancellationToken ct = default)
    {
        if (Evaluaciones.Any(e => e.ReporteId == evaluacion.ReporteId))
        {
            throw new ExcepcionEvaluacionDuplicada();
        }

        Evaluaciones.Add(evaluacion);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EvaluacionCumplimiento>> ListarPorBecaAsync(Guid becaId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<EvaluacionCumplimiento>>(Evaluaciones.Where(e => e.BecaId == becaId).ToList());

    public Task<IReadOnlyList<ReportePendienteEvaluacion>> ListarPendientesAsync(
        IReadOnlyCollection<Guid> programaIds,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        var resultado =
            from r in repositorios.Reportes
            join b in referencias.Becas on r.BecaId equals b.BecaId
            where programaIds.Contains(b.ProgramaId)
                  && (codigoPeriodo == null || r.Periodo.Valor == codigoPeriodo)
                  && Evaluaciones.All(e => e.ReporteId != r.Id)
            select new ReportePendienteEvaluacion(
                r.Id, r.BecaId, b.ProgramaId, b.PostulanteId, r.Periodo.Valor, r.Origen, r.Tardio, r.EntregadoUtc);

        return Task.FromResult<IReadOnlyList<ReportePendienteEvaluacion>>(resultado.ToList());
    }
}
