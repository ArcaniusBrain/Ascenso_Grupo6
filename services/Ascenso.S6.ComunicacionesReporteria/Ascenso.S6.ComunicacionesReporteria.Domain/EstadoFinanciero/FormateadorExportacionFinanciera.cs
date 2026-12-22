using System.Globalization;
using System.Text;
using System.Text.Json;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;

public sealed record ArchivoFormateadoFinanciero(
    string NombreArchivo,
    string ContentType,
    byte[] Contenido);

/// <summary>
/// Serializa una instantánea inmutable del estado financiero en CSV (UTF-8 con BOM, RFC 4180) o JSON
/// sin recalcular cifras ni incluir datos socioeconómicos individuales (HU-23.1 Esc. 5, 6 y 9).
/// </summary>
public static class FormateadorExportacionFinanciera
{
    private static readonly UTF8Encoding Utf8ConBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private const string EncabezadoCsv =
        "programaId;snapshotId;calculadoEnUtc;moneda;presupuestoTotal;comprometido;" +
        "comprometidoBecas;comprometidoOfertasPendientes;comprometidoRenovacionesPendientes;" +
        "desembolsado;disponible;becasActivas;becasSuspendidas;becasInactivas;becasRevocadas;" +
        "ofertasPendientesCantidad;renovacionesPendientesCantidad;sinMovimientos";

    public static FormatoExportacionFinanciera ParsearFormato(string? formato)
    {
        if (string.IsNullOrWhiteSpace(formato))
        {
            return FormatoExportacionFinanciera.CSV;
        }

        return formato.Trim().ToUpperInvariant() switch
        {
            "CSV" => FormatoExportacionFinanciera.CSV,
            "JSON" => FormatoExportacionFinanciera.JSON,
            _ => throw new ExcepcionDeDominio(
                "El formato de exportación debe ser CSV o JSON.",
                "FORMATO_EXPORTACION_INVALIDO")
        };
    }

    public static ArchivoFormateadoFinanciero Formatear(
        ResultadoEstadoFinanciero resultado,
        Guid snapshotId,
        DateTimeOffset calculadoEnUtc,
        FormatoExportacionFinanciera formato)
    {
        var marcaTiempo = calculadoEnUtc.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        return formato switch
        {
            FormatoExportacionFinanciera.CSV => FormatearCsv(resultado, snapshotId, calculadoEnUtc, marcaTiempo),
            FormatoExportacionFinanciera.JSON => FormatearJson(resultado, snapshotId, calculadoEnUtc, marcaTiempo),
            _ => throw new ExcepcionDeDominio(
                "El formato de exportación debe ser CSV o JSON.",
                "FORMATO_EXPORTACION_INVALIDO")
        };
    }

    private static ArchivoFormateadoFinanciero FormatearCsv(
        ResultadoEstadoFinanciero r,
        Guid snapshotId,
        DateTimeOffset calculadoEnUtc,
        string marcaTiempo)
    {
        var valores = new[]
        {
            r.ProgramaId.ToString("D"),
            snapshotId.ToString("D"),
            calculadoEnUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            r.Moneda,
            FormatearMonto(r.PresupuestoTotal),
            FormatearMonto(r.Comprometido),
            FormatearMonto(r.ComprometidoBecas),
            FormatearMonto(r.ComprometidoOfertasPendientes),
            FormatearMonto(r.ComprometidoRenovacionesPendientes),
            FormatearMonto(r.Desembolsado),
            FormatearMonto(r.Disponible),
            r.DesgloseBecas.Activas.ToString(CultureInfo.InvariantCulture),
            r.DesgloseBecas.Suspendidas.ToString(CultureInfo.InvariantCulture),
            r.DesgloseBecas.Inactivas.ToString(CultureInfo.InvariantCulture),
            r.DesgloseBecas.Revocadas.ToString(CultureInfo.InvariantCulture),
            r.DesgloseBecas.OfertasPendientesCantidad.ToString(CultureInfo.InvariantCulture),
            r.DesgloseBecas.RenovacionesPendientesCantidad.ToString(CultureInfo.InvariantCulture),
            r.SinMovimientos ? "true" : "false"
        };

        var fila = string.Join(";", valores.Select(EscaparCsv));
        var contenidoTexto = $"{EncabezadoCsv}\r\n{fila}\r\n";

        var bom = Utf8ConBom.GetPreamble();
        var cuerpo = Utf8ConBom.GetBytes(contenidoTexto);
        var bytes = new byte[bom.Length + cuerpo.Length];
        Buffer.BlockCopy(bom, 0, bytes, 0, bom.Length);
        Buffer.BlockCopy(cuerpo, 0, bytes, bom.Length, cuerpo.Length);

        return new ArchivoFormateadoFinanciero(
            $"estado-financiero-{r.ProgramaId:N}-{marcaTiempo}.csv",
            "text/csv; charset=utf-8",
            bytes);
    }

    private static ArchivoFormateadoFinanciero FormatearJson(
        ResultadoEstadoFinanciero r,
        Guid snapshotId,
        DateTimeOffset calculadoEnUtc,
        string marcaTiempo)
    {
        var carga = new
        {
            programaId = r.ProgramaId,
            snapshotId,
            calculadoEnUtc = calculadoEnUtc.ToUniversalTime(),
            moneda = r.Moneda,
            presupuestoTotal = r.PresupuestoTotal,
            comprometido = r.Comprometido,
            comprometidoBecas = r.ComprometidoBecas,
            comprometidoOfertasPendientes = r.ComprometidoOfertasPendientes,
            comprometidoRenovacionesPendientes = r.ComprometidoRenovacionesPendientes,
            desembolsado = r.Desembolsado,
            disponible = r.Disponible,
            desgloseBecas = new
            {
                activas = r.DesgloseBecas.Activas,
                suspendidas = r.DesgloseBecas.Suspendidas,
                inactivas = r.DesgloseBecas.Inactivas,
                revocadas = r.DesgloseBecas.Revocadas,
                ofertasPendientesCantidad = r.DesgloseBecas.OfertasPendientesCantidad,
                renovacionesPendientesCantidad = r.DesgloseBecas.RenovacionesPendientesCantidad
            },
            sinMovimientos = r.SinMovimientos
        };

        return new ArchivoFormateadoFinanciero(
            $"estado-financiero-{r.ProgramaId:N}-{marcaTiempo}.json",
            "application/json; charset=utf-8",
            JsonSerializer.SerializeToUtf8Bytes(carga, JsonOptions));
    }

    private static string FormatearMonto(decimal valor) =>
        valor.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

    private static string EscaparCsv(string valor)
    {
        if (valor.Contains(';') || valor.Contains('"') || valor.Contains('\r') || valor.Contains('\n'))
        {
            return $"\"{valor.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return valor;
    }
}
