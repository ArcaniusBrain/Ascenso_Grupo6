using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Reglas de dominio para el despacho de recordatorios proactivos diarios
/// (RF-30 · HU-30.1, C3, R20, R30).
/// </summary>
public static class EvaluadorRecordatoriosDominio
{
    private static readonly HashSet<string> EstadosFinalesExcluidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "RETIRADA",
        "NO_ELEGIBLE",
        "NO ELEGIBLE",
        "RECHAZADA",
        "CONCLUIDA",
        "REVOCADA"
    };

    public static bool EsEstadoExcluido(string? estadoCaso)
    {
        if (string.IsNullOrWhiteSpace(estadoCaso))
        {
            return false;
        }

        var normalizado = estadoCaso.Trim();
        return EstadosFinalesExcluidos.Contains(normalizado);
    }

    /// <summary>
    /// Determina si corresponde enviar un recordatorio en la fecha actual (UTC-4).
    /// Excluye casos cumplidos, estados finales (Retirada, No elegible, Rechazada, Concluida, Revocada)
    /// y fechas vencidas o en curso del mismo día límite (anticipación &lt;= 0).
    /// Incluye explícitamente becas en estado Inactiva (C3, R30).
    /// </summary>
    public static bool DebeEnviarRecordatorio(
        DateOnly fechaHoyUtc4,
        DateOnly fechaLimiteUtc4,
        string? estadoCaso,
        bool cumplido,
        IReadOnlyCollection<int> diasAnticipacionConfigurados,
        out int diasRestantes)
    {
        diasRestantes = fechaLimiteUtc4.DayNumber - fechaHoyUtc4.DayNumber;

        if (cumplido || EsEstadoExcluido(estadoCaso))
        {
            return false;
        }

        if (diasRestantes <= 0)
        {
            return false;
        }

        return diasAnticipacionConfigurados.Contains(diasRestantes);
    }

    /// <summary>
    /// Un plazo sigue vigente durante todo el día límite hasta las 23:59 (UTC-4) inclusive (R20, HU-30.1 Escenario 14).
    /// </summary>
    public static bool EstaPlazoVigente(DateTimeOffset momentoUtc, DateOnly fechaLimiteUtc4)
    {
        var momentoCaracas = RelojSistemaCaracas.ConvertirACaracas(momentoUtc);
        var finDeDiaCaracas = RelojSistemaCaracas.FinDeDiaCaracas(fechaLimiteUtc4);
        return momentoCaracas <= finDeDiaCaracas;
    }

    public static string ConstruirHitoRecordatorio(TipoPlazoRecordatorio tipoPlazo) =>
        $"RECORDATORIO_{tipoPlazo}";
}
