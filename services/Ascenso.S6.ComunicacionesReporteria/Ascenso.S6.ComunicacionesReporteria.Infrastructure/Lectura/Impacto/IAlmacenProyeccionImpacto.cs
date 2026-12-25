using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;

/// <summary>
/// Puerto interno de escritura del proyector CQRS de reportes de impacto (RF-33, ADR-07, ADR-13).
/// Implementado en MongoDB (<see cref="ProyeccionImpactoMongo"/>) cuando <c>LecturaMongo</c> está habilitado
/// y con respaldo EF Core (<c>RepositorioProyeccionImpactoEfCore</c>) para entornos locales sin MongoDB.
/// </summary>
public interface IAlmacenProyeccionImpacto
{
    Task<bool> ExisteInboxAsync(string consumidor, Guid eventId, CancellationToken ct = default);

    Task RegistrarInboxAsync(
        string consumidor,
        Guid eventId,
        string eventType,
        DateTimeOffset procesadoEnUtc,
        CancellationToken ct = default);

    Task AsegurarPeriodoAsync(string codigoPeriodo, CancellationToken ct = default);

    Task<string?> ObtenerPeriodoMasRecienteAsync(CancellationToken ct = default);

    Task UpsertAporteAsync(
        Guid aporteId,
        Guid donanteId,
        string nombreDonante,
        Guid programaId,
        string codigoPeriodo,
        decimal monto,
        string moneda,
        CancellationToken ct = default);

    Task UpsertPagoConfirmadoAsync(
        Guid pagoId,
        Guid programaId,
        string codigoPeriodo,
        decimal monto,
        string moneda,
        CancellationToken ct = default);

    Task MarcarIncidenciaPagoAsync(
        Guid pagoId,
        EstadoDesembolsoProyectado estadoIncidencia,
        string? codigoPeriodo = null,
        CancellationToken ct = default);

    Task GuardarCambiosSiAplicaAsync(CancellationToken ct = default);
}
