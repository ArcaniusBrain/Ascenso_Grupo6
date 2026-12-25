using System.Globalization;
using System.Text;
using System.Text.Json;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;

public sealed record ArchivoFormateadoAuditoria(
    string ContentType,
    string Extension,
    byte[] Contenido);

/// <summary>
/// Serializa exportaciones de auditoría sanitizadas en CSV (UTF-8 con BOM y escape RFC 4180) por defecto
/// o JSON estructurado (RF-36, HU-36.1, provisional Anexo B #1).
/// </summary>
public static class FormateadorExportacionAuditoria
{
    private static readonly UTF8Encoding Utf8ConBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private const string EncabezadoUsoFondosCsv =
        "tipo_fila;programa_id;moneda;presupuesto_total;comprometido;desembolsado;disponible;" +
        "observacion;beca_id;desembolso_id;pago_id;fecha_pago;monto;metodo;destinatario;estado;codigo_periodo";

    private const string EncabezadoDecisionesCsv =
        "registro_decision_id;tipo_decision;tipo_sujeto;sujeto_id;programa_id;actor;actor_rol;" +
        "actor_es_sistema;ocurrido_en_utc;justificacion;estado_anterior;estado_nuevo;servicio_origen";

    public static TipoExportacionAuditoria ParsearTipo(string? tipo)
    {
        if (string.IsNullOrWhiteSpace(tipo))
        {
            throw new ExcepcionDeDominio(
                "Indica el tipo de exportación: USO_FONDOS o REGISTRO_DECISIONES.",
                "TIPO_EXPORTACION_INVALIDO");
        }

        return tipo.Trim().ToUpperInvariant() switch
        {
            "USO_FONDOS" => TipoExportacionAuditoria.USO_FONDOS,
            "REGISTRO_DECISIONES" => TipoExportacionAuditoria.REGISTRO_DECISIONES,
            _ => throw new ExcepcionDeDominio(
                "El tipo de exportación debe ser USO_FONDOS o REGISTRO_DECISIONES.",
                "TIPO_EXPORTACION_INVALIDO")
        };
    }

    public static FormatoExportacionAuditoria ParsearFormato(string? formato)
    {
        if (string.IsNullOrWhiteSpace(formato))
        {
            return FormatoExportacionAuditoria.CSV;
        }

        return formato.Trim().ToUpperInvariant() switch
        {
            "CSV" => FormatoExportacionAuditoria.CSV,
            "JSON" => FormatoExportacionAuditoria.JSON,
            _ => throw new ExcepcionDeDominio(
                "El formato de exportación debe ser CSV o JSON.",
                "FORMATO_EXPORTACION_INVALIDO")
        };
    }

    public static ArchivoFormateadoAuditoria Formatear(
        ExportacionAuditoriaContenido contenido,
        FormatoExportacionAuditoria formato)
    {
        ArgumentNullException.ThrowIfNull(contenido);

        return formato switch
        {
            FormatoExportacionAuditoria.CSV => FormatearCsv(contenido),
            FormatoExportacionAuditoria.JSON => FormatearJson(contenido),
            _ => throw new ExcepcionDeDominio(
                "El formato de exportación debe ser CSV o JSON.",
                "FORMATO_EXPORTACION_INVALIDO")
        };
    }

    private static ArchivoFormateadoAuditoria FormatearCsv(ExportacionAuditoriaContenido contenido)
    {
        var sb = new StringBuilder();

        if (contenido.Tipo == TipoExportacionAuditoria.USO_FONDOS)
        {
            sb.Append(EncabezadoUsoFondosCsv).Append("\r\n");
            foreach (var p in contenido.Programas)
            {
                var resumen = new[]
                {
                    "RESUMEN_PROGRAMA",
                    p.ProgramaId.ToString("D"),
                    p.Moneda,
                    FormatearMonto(p.PresupuestoTotal),
                    FormatearMonto(p.Comprometido),
                    FormatearMonto(p.Desembolsado),
                    FormatearMonto(p.Disponible),
                    p.MensajeDesembolsos ?? string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    string.Empty
                };
                sb.Append(string.Join(";", resumen.Select(EscaparCsv))).Append("\r\n");

                foreach (var d in p.Desembolsos)
                {
                    var fila = new[]
                    {
                        "DESEMBOLSO",
                        d.ProgramaId.ToString("D"),
                        d.Moneda,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        string.Empty,
                        d.BecaId.ToString("D"),
                        d.DesembolsoId?.ToString("D") ?? string.Empty,
                        d.PagoId.ToString("D"),
                        d.FechaPago?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                        FormatearMonto(d.Monto),
                        d.Metodo,
                        d.Destinatario,
                        d.Estado,
                        d.CodigoPeriodo ?? string.Empty
                    };
                    sb.Append(string.Join(";", fila.Select(EscaparCsv))).Append("\r\n");
                }
            }
        }
        else
        {
            sb.Append(EncabezadoDecisionesCsv).Append("\r\n");
            foreach (var d in contenido.Decisiones)
            {
                var fila = new[]
                {
                    d.RegistroDecisionId.ToString("D"),
                    d.TipoDecision,
                    d.TipoSujeto,
                    d.SujetoId,
                    d.ProgramaId?.ToString("D") ?? string.Empty,
                    d.Actor,
                    d.ActorRol,
                    d.ActorEsSistema ? "true" : "false",
                    d.OcurridoEnUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                    d.Justificacion,
                    d.EstadoAnterior ?? string.Empty,
                    d.EstadoNuevo ?? string.Empty,
                    d.ServicioOrigen
                };
                sb.Append(string.Join(";", fila.Select(EscaparCsv))).Append("\r\n");
            }
        }

        var bom = Utf8ConBom.GetPreamble();
        var cuerpo = Utf8ConBom.GetBytes(sb.ToString());
        var bytes = new byte[bom.Length + cuerpo.Length];
        Buffer.BlockCopy(bom, 0, bytes, 0, bom.Length);
        Buffer.BlockCopy(cuerpo, 0, bytes, bom.Length, cuerpo.Length);

        return new ArchivoFormateadoAuditoria("text/csv; charset=utf-8", "csv", bytes);
    }

    private static ArchivoFormateadoAuditoria FormatearJson(ExportacionAuditoriaContenido contenido)
    {
        object carga = contenido.Tipo == TipoExportacionAuditoria.USO_FONDOS
            ? new
            {
                versionEsquema = 1,
                tipo = contenido.Tipo.ToString(),
                programaId = contenido.ProgramaId,
                generadoEnUtc = contenido.GeneradoEnUtc.ToUniversalTime(),
                programas = contenido.Programas
            }
            : new
            {
                versionEsquema = 1,
                tipo = contenido.Tipo.ToString(),
                programaId = contenido.ProgramaId,
                generadoEnUtc = contenido.GeneradoEnUtc.ToUniversalTime(),
                decisiones = contenido.Decisiones
            };

        return new ArchivoFormateadoAuditoria(
            "application/json; charset=utf-8",
            "json",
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
