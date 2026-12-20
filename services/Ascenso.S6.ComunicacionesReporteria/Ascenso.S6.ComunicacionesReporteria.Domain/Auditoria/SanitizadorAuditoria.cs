using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;

/// <summary>
/// Capa centralizada de sanitización para exportaciones de auditoría (RF-36, HU-36.1, Anexo A).
/// Aplica lista blanca estricta de identificadores opacos y campos permitidos —sin volcar DatosResumenJson crudo,
/// cédulas, datos socioeconómicos ni cuentas bancarias sin máscara—, alineada con ServicioAnonimizacionImpacto.
/// </summary>
public static class SanitizadorAuditoria
{
    public const string MensajeSinDesembolsos = "Sin desembolsos registrados";
    public const string MetodoNoEspecificado = "No especificado";
    public const string DestinatarioNoEspecificado = "No especificado";
    public const string ActorSistema = "SISTEMA";

    public static ExportacionAuditoriaContenido ConstruirUsoFondos(
        Guid? programaIdFiltro,
        IReadOnlyList<(ResultadoEstadoFinanciero Estado, IReadOnlyList<DesembolsoAuditoriaEntrada> Desembolsos)> programas,
        DateTimeOffset generadoEnUtc)
    {
        ArgumentNullException.ThrowIfNull(programas);

        var programasSanitizados = programas
            .OrderBy(p => p.Estado.ProgramaId)
            .Select(p =>
            {
                var estado = p.Estado;
                var desembolsos = (p.Desembolsos ?? [])
                    .OrderBy(d => d.FechaPago.HasValue ? 0 : 1)
                    .ThenBy(d => d.FechaPago)
                    .ThenBy(d => d.PagoId)
                    .Select(d => new DesembolsoAuditoriaSanitizado(
                        d.ProgramaId,
                        d.BecaId,
                        d.DesembolsoId,
                        d.PagoId,
                        d.FechaPago,
                        d.Monto,
                        NormalizarTexto(d.Moneda, CalculadoraEstadoFinanciero.MonedaPorDefecto).ToUpperInvariant(),
                        NormalizarTexto(d.Metodo, MetodoNoEspecificado),
                        NormalizarTexto(d.Destinatario, DestinatarioNoEspecificado),
                        NormalizarTexto(d.Estado, "PENDIENTE").ToUpperInvariant(),
                        string.IsNullOrWhiteSpace(d.CodigoPeriodo) ? null : d.CodigoPeriodo.Trim()))
                    .ToList();

                var sinDesembolsos = desembolsos.Count == 0;

                return new UsoFondosProgramaAuditoria(
                    estado.ProgramaId,
                    NormalizarTexto(estado.Moneda, CalculadoraEstadoFinanciero.MonedaPorDefecto).ToUpperInvariant(),
                    estado.PresupuestoTotal,
                    estado.Comprometido,
                    estado.ComprometidoBecas,
                    estado.ComprometidoOfertasPendientes,
                    estado.ComprometidoRenovacionesPendientes,
                    estado.Desembolsado,
                    estado.Disponible,
                    estado.DesgloseBecas,
                    sinDesembolsos,
                    sinDesembolsos ? MensajeSinDesembolsos : null,
                    desembolsos);
            })
            .ToList();

        return new ExportacionAuditoriaContenido(
            TipoExportacionAuditoria.USO_FONDOS,
            programaIdFiltro,
            generadoEnUtc,
            programasSanitizados,
            []);
    }

    public static ExportacionAuditoriaContenido ConstruirRegistroDecisiones(
        Guid? programaIdFiltro,
        IReadOnlyList<DecisionAuditoriaEntrada> decisiones,
        DateTimeOffset generadoEnUtc)
    {
        ArgumentNullException.ThrowIfNull(decisiones);

        var decisionesSanitizadas = decisiones
            .OrderBy(d => d.OcurridoEnUtc)
            .ThenBy(d => d.RegistroDecisionId)
            .Select(d =>
            {
                var actor = d.ActorEsSistema || !d.ActorUsuarioId.HasValue || d.ActorUsuarioId.Value == Guid.Empty
                    ? ActorSistema
                    : d.ActorUsuarioId.Value.ToString("D");

                return new DecisionAuditoriaSanitizada(
                    d.RegistroDecisionId,
                    NormalizarTexto(d.TipoDecision, "DESCONOCIDO"),
                    NormalizarTexto(d.TipoSujeto, "DESCONOCIDO"),
                    NormalizarTexto(d.SujetoId, string.Empty),
                    d.ProgramaId,
                    actor,
                    NormalizarTexto(d.ActorRol, string.Empty),
                    d.ActorEsSistema,
                    d.OcurridoEnUtc.ToUniversalTime(),
                    NormalizarTexto(d.Justificacion, string.Empty),
                    NormalizarOpcional(d.EstadoAnterior),
                    NormalizarOpcional(d.EstadoNuevo),
                    NormalizarTexto(d.ServicioOrigen, string.Empty));
            })
            .ToList();

        return new ExportacionAuditoriaContenido(
            TipoExportacionAuditoria.REGISTRO_DECISIONES,
            programaIdFiltro,
            generadoEnUtc,
            [],
            decisionesSanitizadas);
    }

    private static string NormalizarTexto(string? valor, string respaldo) =>
        string.IsNullOrWhiteSpace(valor) ? respaldo : valor.Trim();

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
