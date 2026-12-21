using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Datos proyectados localmente en <c>s4_becas</c> para mostrar y validar el calendario de desembolsos (RF-19, HU-19.1).
/// </summary>
public sealed record ReferenciasCalendarioDto(
    string NombrePrograma,
    decimal? MontoPorPeriodoPrograma,
    ModalidadPago? ModalidadPrograma,
    string NombreBecario,
    string? NombreUniversidad);

/// <summary>
/// Puerto de consulta de referencias locales de programa, persona y universidad para el calendario de desembolsos (ADR-05).
/// </summary>
public interface IConsultaReferenciasCalendario
{
    Task<ReferenciasCalendarioDto?> ObtenerAsync(
        Guid programaId,
        Guid postulanteId,
        Guid? universidadId,
        CancellationToken ct = default);
}

/// <summary>
/// Filtro de la bandeja de desembolsos de Finanzas (HU-20.1 paso 1, mostrar-desembolsos-pagos D2).
/// <paramref name="Programas"/> en <c>null</c> significa alcance global; si trae programas, solo esos.
/// </summary>
public sealed record FiltroBandejaDesembolsos(
    DateOnly Desde,
    DateOnly Hasta,
    IReadOnlyCollection<Guid>? Programas,
    Guid? ProgramaId,
    EstadoDesembolso? Estado);

/// <summary>Filtro de las becas con su calendario de un periodo (HU-19.1 paso 1, mostrar-desembolsos-pagos D2).</summary>
public sealed record FiltroCalendariosFinanzas(
    string CodigoPeriodo,
    IReadOnlyCollection<Guid>? Programas,
    Guid? ProgramaId,
    bool SoloIncompletos);

/// <summary>Pago registrado pendiente de confirmar de un desembolso de la bandeja (HU-20.1 paso 4).</summary>
public sealed record PagoPendienteBandejaDto(
    Guid PagoId,
    DateOnly Fecha,
    decimal Monto,
    string Moneda,
    string Metodo);

/// <summary>Fila de la bandeja de desembolsos de Finanzas (Figma 10; HU-19.1, HU-20.1, HU-20.2).</summary>
public sealed record DesembolsoBandejaDto(
    Guid DesembolsoId,
    Guid BecaId,
    Guid ProgramaId,
    string ProgramaNombre,
    string BecarioNombre,
    string CodigoPeriodo,
    DateOnly FechaPrevista,
    decimal Monto,
    string Moneda,
    string Destinatario,
    string DestinatarioNombre,
    string Estado,
    string EstadoBeca,
    string? TipoIncidencia,
    PagoPendienteBandejaDto? PagoPendiente);

/// <summary>Beca con lo aprobado y lo programado (sin cancelados) de un periodo (HU-19.1 paso 1).</summary>
public sealed record CalendarioBecaResumenDto(
    Guid BecaId,
    Guid ProgramaId,
    string ProgramaNombre,
    string BecarioNombre,
    string EstadoBeca,
    string CodigoPeriodo,
    decimal MontoAprobado,
    decimal TotalProgramado,
    string Moneda);

/// <summary>
/// Lecturas de solo lectura de la bandeja de Finanzas en <c>s4_becas</c>, sin cargar agregados (ADR-05; molde
/// <c>IConsultaPausasBeca</c>). Los nombres salen de las proyecciones locales de persona, programa y universidad.
/// </summary>
public interface IConsultaBandejaDesembolsos
{
    Task<IReadOnlyList<DesembolsoBandejaDto>> ListarDesembolsosAsync(
        FiltroBandejaDesembolsos filtro,
        CancellationToken ct = default);

    Task<IReadOnlyList<CalendarioBecaResumenDto>> ListarCalendariosAsync(
        FiltroCalendariosFinanzas filtro,
        CancellationToken ct = default);
}
