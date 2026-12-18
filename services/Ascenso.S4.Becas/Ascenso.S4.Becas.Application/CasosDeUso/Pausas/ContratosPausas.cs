using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Pausas;

/// <summary>Decisión del coordinador sobre una solicitud de pausa (HU-27.1 paso 7).</summary>
public enum DecisionSolicitudPausa
{
    Aprobar,
    Rechazar
}

/// <summary>Solicitud de pausa registrada (respuesta de <c>POST /api/v1/becas/{becaId}/pausas</c>).</summary>
public sealed record SolicitudPausaRegistradaDto(
    Guid SolicitudId,
    Guid BecaId,
    string Estado,
    string Motivo,
    int DuracionMeses,
    DateTimeOffset SolicitadaUtc,
    string EstadoBeca,
    int Version);

public sealed record SolicitudPausaDto(
    Guid SolicitudId,
    string Motivo,
    int DuracionMeses,
    string Explicacion,
    string Estado,
    DateTimeOffset SolicitadaUtc,
    DateTimeOffset? ResueltaUtc,
    string? JustificacionResolucion,
    Guid? SuspensionId);

public sealed record PausaVigenteDto(Guid SuspensionId, DateTimeOffset InicioUtc, DateOnly FechaVencimiento);

/// <summary>Solicitudes de la beca y pausa vigente (<c>GET /api/v1/becas/{becaId}/pausas</c>).</summary>
public sealed record PausasBecaDto(
    Guid BecaId,
    string Estado,
    PausaVigenteDto? PausaVigente,
    IReadOnlyList<SolicitudPausaDto> Solicitudes);

internal static class PausasComun
{
    public const string EventoBecaSuspendida = "BecaSuspendida.v1";
    public const string EventoBecaActivada = "BecaActivada.v1";
    public const string EventoBecaInactivada = "BecaInactivada.v1";
    public const string EventoRevisionSuspensionAlcanzada = "RevisionSuspensionAlcanzada.v1";

    public static string NombreMotivo(MotivoPausa motivo) => motivo switch
    {
        MotivoPausa.LicenciaMedica => "LICENCIA_MEDICA",
        _ => "RETIRO_TEMPORAL"
    };

    public static string NombreEstado(EstadoSolicitudPausa estado) => estado switch
    {
        EstadoSolicitudPausa.Aprobada => "APROBADA",
        EstadoSolicitudPausa.Rechazada => "RECHAZADA",
        _ => "PENDIENTE"
    };

    public static string NombreResultado(ResultadoVerificacionAcademica resultado) => resultado switch
    {
        ResultadoVerificacionAcademica.Favorable => "FAVORABLE",
        _ => "NO_FAVORABLE"
    };

    /// <summary>Periodo más reciente de la beca, como lo publica la reanudación (HU-21.2).</summary>
    public static string CodigoPeriodoVigente(Beca beca) =>
        beca.Tramos
            .Select(t => t.Periodo.Valor)
            .OrderBy(p => p, StringComparer.Ordinal)
            .LastOrDefault() ?? string.Empty;

    public static SolicitudPausaDto ADto(SolicitudPausa s) => new(
        s.Id,
        NombreMotivo(s.Motivo),
        s.DuracionMeses,
        s.Explicacion,
        NombreEstado(s.Estado),
        s.SolicitadaUtc,
        s.ResueltaUtc,
        s.JustificacionResolucion,
        s.SuspensionId);
}
