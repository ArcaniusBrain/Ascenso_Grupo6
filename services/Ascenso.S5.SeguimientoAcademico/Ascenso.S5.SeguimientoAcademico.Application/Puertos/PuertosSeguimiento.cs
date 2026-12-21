using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S5.SeguimientoAcademico.Application.Puertos;

/// <summary>
/// Beca conocida por S5 en su referencia local (ACL, no es agregado). Se alimenta con <c>BecaActivada.v1</c> de S4.
/// <c>PropietarioUsuarioId</c> sigue la convención de S4 (<c>PostulanteId</c> del becario; design.md §4).
/// </summary>
public sealed record ReferenciaBeca(
    Guid BecaId,
    Guid ProgramaId,
    Guid? UniversidadId,
    Guid PostulanteId,
    Guid PropietarioUsuarioId,
    string CodigoPeriodo);

/// <summary>Universidad aliada conocida por S5 (referencia local sembrada hasta que S2 publique su evento).</summary>
public sealed record ReferenciaUniversidad(Guid UniversidadId, string Nombre, string ViaDatosAcademicos);

/// <summary>Reporte tardío visto desde la referencia de becas, para la alerta del coordinador (HU-24.1 E3).</summary>
public sealed record ReporteTardio(
    Guid ReporteId,
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string CodigoPeriodo,
    DateTimeOffset EntregadoUtc);

/// <summary>Reporte por API cuyo estado de matrícula no se reconoció (ADR-29 §4).</summary>
public sealed record ReporteMatriculaNoReconocida(
    Guid ReporteId,
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string CodigoPeriodo,
    string EstadoMatricula,
    DateTimeOffset EntregadoUtc);

/// <summary>Consulta de la referencia local de becas. Los filtros se aplican en la consulta de datos (Anexo A).</summary>
public interface IConsultaBecasSeguimiento
{
    Task<ReferenciaBeca?> ObtenerAsync(Guid becaId, CancellationToken ct = default);

    Task<IReadOnlyList<ReferenciaBeca>> ListarPorPropietarioAsync(Guid usuarioId, CancellationToken ct = default);

    Task<IReadOnlyList<ReferenciaBeca>> ListarPorUniversidadAsync(Guid universidadId, CancellationToken ct = default);

    /// <summary>Becas de una persona en una universidad: puede tener más de una (C2, HU-24.3).</summary>
    Task<IReadOnlyList<ReferenciaBeca>> ListarPorPersonaYUniversidadAsync(
        Guid postulanteId,
        Guid universidadId,
        CancellationToken ct = default);
}

/// <summary>Periodos académicos registrados conocidos por S5 (HU-24.1 FA-3).</summary>
public interface IConsultaPeriodosRegistrados
{
    Task<IReadOnlyList<string>> ListarAsync(CancellationToken ct = default);

    Task<bool> EstaRegistradoAsync(string codigoPeriodo, CancellationToken ct = default);
}

/// <summary>Universidades aliadas conocidas por S5.</summary>
public interface IConsultaUniversidades
{
    Task<ReferenciaUniversidad?> ObtenerAsync(Guid universidadId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresAsync(IReadOnlyCollection<Guid> universidadIds, CancellationToken ct = default);
}

/// <summary>Nombres de las personas becarias (referencia local, sin datos socioeconómicos).</summary>
public interface IConsultaPersonas
{
    Task<IReadOnlyDictionary<Guid, string>> ObtenerNombresAsync(IReadOnlyCollection<Guid> postulanteIds, CancellationToken ct = default);
}

/// <summary>Consultas de lectura sobre los reportes académicos que cruzan con la referencia de becas.</summary>
public interface IConsultaReportesSeguimiento
{
    Task<IReadOnlyList<ReporteTardio>> ListarTardiosAsync(
        IReadOnlyCollection<Guid> programaIds,
        string? codigoPeriodo,
        CancellationToken ct = default);

    /// <summary>
    /// Reportes recibidos por API con un estado de matrícula sin clasificar (ADR-29 §4, HU-24.3), de los programas
    /// indicados o de la universidad indicada; con <paramref name="programaId"/>, solo los de ese programa.
    /// </summary>
    Task<IReadOnlyList<ReporteMatriculaNoReconocida>> ListarMatriculaNoReconocidaAsync(
        IReadOnlyCollection<Guid>? programaIds,
        Guid? universidadId,
        Guid? programaId,
        string? codigoPeriodo,
        CancellationToken ct = default);
}

/// <summary>Evento de integración que se escribe en el Outbox junto con el cambio del agregado (ADR-13).</summary>
public sealed record EventoIntegracionSaliente(
    string EventType,
    int SchemaVersion,
    Guid AggregateId,
    object Payload,
    Guid CorrelationId,
    DateTimeOffset OccurredAtUtc);

/// <summary>
/// Confirma en una sola transacción local el agregado nuevo, su <see cref="RegistroDecision"/> y sus mensajes de
/// Outbox (ADR-12, D-6). Una transacción, un agregado.
/// </summary>
public interface IUnidadTrabajoSeguimiento
{
    Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default);

    /// <summary>Confirma un cambio que no es una decisión (por ejemplo, registrar un plazo).</summary>
    Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default);
}

/// <summary>Otro coordinador registró el mismo plazo entre la lectura y la escritura (índice único).</summary>
public sealed class ExcepcionPlazoDuplicado(Exception? causa = null)
    : ExcepcionDeDominio(Domain.Agregados.MensajesSeguimiento.PlazoYaRegistrado, "PLAZO_YA_REGISTRADO")
{
    public Exception? Causa { get; } = causa;
}
