namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Duración máxima de pausa del programa (meses) proyectada en s4_becas desde
/// <c>CondicionesPermanenciaConfiguradas.v1</c> de S2 (HU-11.2, C17; design.md §2). Devuelve <c>null</c> si S4 todavía
/// no recibió las condiciones del programa: el dominio rechaza la solicitud sin asumir un valor (D-5).
/// </summary>
public interface IConsultaDuracionMaxPausa
{
    Task<int?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>Solicitud de pausa pendiente que ve el coordinador del programa (HU-27.1 paso 6).</summary>
public sealed record SolicitudPausaPendienteDto(
    Guid SolicitudId,
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string? NombreBecario,
    string? Cedula,
    string Motivo,
    int DuracionMeses,
    string Explicacion,
    DateTimeOffset SolicitadaUtc);

/// <summary>Beca Suspendida por una pausa vigente, ofrecida en el flujo de reactivación (HU-27.2 FA-3, FA-4).</summary>
public sealed record BecaEnPausaDto(
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string? NombreBecario,
    string? Cedula,
    Guid SuspensionId,
    DateTimeOffset InicioUtc,
    DateOnly FechaVencimiento);

/// <summary>
/// Consultas de lectura de la pausa en s4_becas (RF-27). Están fuera de <c>IBecaRepository</c> porque no cargan el
/// agregado: listan para el coordinador y para el proceso programado de vencimiento.
/// </summary>
public interface IConsultaPausasBeca
{
    /// <summary>
    /// Becas Suspendida por una pausa vigente cuyo día de vencimiento ya llegó en UTC-4 (<paramref name="hoyCaracas"/>)
    /// y que todavía requieren aviso o vencimiento (HU-27.2 E7 y E8). El dominio decide qué corresponde a cada una.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarIdsConPausaPorAvisarOVencidaAsync(DateOnly hoyCaracas, CancellationToken ct = default);

    Task<IReadOnlyList<SolicitudPausaPendienteDto>> ListarSolicitudesPendientesAsync(
        IReadOnlyCollection<Guid> programas,
        CancellationToken ct = default);

    Task<IReadOnlyList<BecaEnPausaDto>> ListarBecasEnPausaAsync(
        IReadOnlyCollection<Guid> programas,
        CancellationToken ct = default);
}
