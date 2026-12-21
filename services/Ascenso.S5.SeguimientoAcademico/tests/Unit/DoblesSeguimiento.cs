using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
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

    public Task<IReadOnlyList<ReferenciaBeca>> ListarPorPersonaYUniversidadAsync(Guid postulanteId, Guid universidadId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ReferenciaBeca>>(
            Becas.Where(b => b.PostulanteId == postulanteId && b.UniversidadId == universidadId).ToList());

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

    public Task<bool> ExisteDeApiAsync(Guid becaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
        Task.FromResult(Reportes.Any(r => r.BecaId == becaId && r.Periodo == periodo && r.Origen == OrigenReporte.API_UNIVERSIDAD));

    public Task<IReadOnlyList<ReporteMatriculaNoReconocida>> ListarMatriculaNoReconocidaAsync(
        IReadOnlyCollection<Guid>? programaIds,
        Guid? universidadId,
        Guid? programaId,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        var resultado =
            from r in Reportes
            join b in referencias.Becas on r.BecaId equals b.BecaId
            where r.Origen == OrigenReporte.API_UNIVERSIDAD
                  && r.Matricula.Clasificacion == EstadoMatricula.NO_RECONOCIDO
                  && (universidadId is null ? programaIds!.Contains(b.ProgramaId) : r.UniversidadOrigenId == universidadId)
                  && (programaId == null || b.ProgramaId == programaId)
                  && (codigoPeriodo == null || r.Periodo.Valor == codigoPeriodo)
            select new ReporteMatriculaNoReconocida(
                r.Id, r.BecaId, b.ProgramaId, b.PostulanteId, r.Periodo.Valor, r.Matricula.TextoOriginal, r.EntregadoUtc);

        return Task.FromResult<IReadOnlyList<ReporteMatriculaNoReconocida>>(resultado.ToList());
    }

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

    /// <summary>Número de la decisión (desde 1) cuya transacción falla una vez, como si el proceso se cayera.</summary>
    public int? FallarEnDecision { get; set; }

    public Task ConfirmarDecisionAsync(RegistroDecision registro, IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        if (FallarEnDecision == Decisiones.Count + 1)
        {
            FallarEnDecision = null;
            throw new InvalidOperationException("Caída simulada.");
        }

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

/// <summary>Envíos por API en memoria (HU-24.3).</summary>
internal sealed class LotesEnMemoria : IAlmacenLotes
{
    public List<LoteReportes> Lotes { get; } = [];

    public Task<LoteReportes?> ObtenerAsync(Guid universidadId, Guid loteId, CancellationToken ct = default) =>
        Task.FromResult(Lotes.SingleOrDefault(l => l.UniversidadId == universidadId && l.LoteId == loteId));

    public Task AgregarAsync(LoteReportes lote, CancellationToken ct = default)
    {
        Lotes.Add(lote);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<int>> ListarPendientesAsync(Guid universidadId, Guid loteId, int maximo, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<int>>(
            Filas(universidadId, loteId).Where(f => !f.Completada).Select(f => f.Numero).Order().Take(maximo).ToList());

    public Task<FilaLoteReportes?> ObtenerFilaAsync(Guid universidadId, Guid loteId, int numero, CancellationToken ct = default) =>
        Task.FromResult(Filas(universidadId, loteId).SingleOrDefault(f => f.Numero == numero));

    public Task<IReadOnlyList<FilaLoteReportes>> ListarResueltasAsync(Guid universidadId, Guid loteId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FilaLoteReportes>>(
            Filas(universidadId, loteId).Where(f => f.Completada).OrderBy(f => f.Numero).ToList());

    /// <summary>Simula el rollback de la transacción que cerraba la fila.</summary>
    public void DeshacerCierre(Guid loteId, int numero) =>
        typeof(FilaLoteReportes).GetProperty(nameof(FilaLoteReportes.Completada))!
            .SetValue(Lotes.Single(l => l.LoteId == loteId).Filas.Single(f => f.Numero == numero), false);

    private IEnumerable<FilaLoteReportes> Filas(Guid universidadId, Guid loteId) =>
        Lotes.Where(l => l.UniversidadId == universidadId && l.LoteId == loteId).SelectMany(l => l.Filas);
}

/// <summary>Códigos de estudiante en memoria (R40, DDD-23).</summary>
internal sealed class CodigosEnMemoria : ICodigosEstudiante
{
    private readonly Dictionary<(Guid Universidad, Guid Persona), CodigoEstudiante> _codigos = [];

    public void Asignar(Guid universidadId, Guid postulanteId, string codigo) =>
        _codigos[(universidadId, postulanteId)] = new CodigoEstudiante(codigo);

    public Task<Guid?> ObtenerPersonaAsync(Guid universidadId, string codigoNormalizado, CancellationToken ct = default) =>
        Task.FromResult(_codigos
            .Where(c => c.Key.Universidad == universidadId && c.Value.Normalizado == codigoNormalizado)
            .Select(c => (Guid?)c.Key.Persona)
            .SingleOrDefault());

    public Task<IReadOnlyDictionary<Guid, string>> ListarPorUniversidadAsync(Guid universidadId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(
            _codigos.Where(c => c.Key.Universidad == universidadId).ToDictionary(c => c.Key.Persona, c => c.Value.Valor));

    public Task AsignarAsync(
        Guid universidadId,
        Guid postulanteId,
        CodigoEstudiante codigo,
        Guid asignadoPor,
        DateTimeOffset asignadoUtc,
        CancellationToken ct = default)
    {
        _codigos[(universidadId, postulanteId)] = codigo;
        return Task.CompletedTask;
    }
}
