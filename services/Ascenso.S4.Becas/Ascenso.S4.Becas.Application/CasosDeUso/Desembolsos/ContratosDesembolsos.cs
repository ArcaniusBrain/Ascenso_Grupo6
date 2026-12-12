using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>Entrada de un desembolso al definir o editar el calendario de un periodo (HU-19.1).</summary>
public sealed record EntradaDesembolsoDto(DateOnly FechaPrevista, decimal Monto, string? Moneda = null);

/// <summary>Desembolso individual visible en el calendario de una beca (RF-19, HU-19.1).</summary>
public sealed record DesembolsoCalendarioDto(
    Guid Id,
    string CodigoPeriodo,
    DateOnly FechaPrevista,
    decimal Monto,
    string Moneda,
    string Destinatario,
    string DestinatarioNombre,
    string Estado);

/// <summary>Resumen por tramo aprobado y total actualmente programado/ejecutado (no cancelado) para ese periodo.</summary>
public sealed record TramoCalendarioDto(
    string CodigoPeriodo,
    decimal MontoAprobado,
    decimal TotalProgramado,
    string Moneda,
    string Origen);

/// <summary>Vista completa del calendario de desembolsos de una beca (RF-19, HU-19.1).</summary>
public sealed record CalendarioDesembolsosDto(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string EstadoBeca,
    string? Modalidad,
    decimal? MontoPorPeriodoPrograma,
    bool ProgramaConfigurado,
    bool PuedeEditar,
    string? MotivoNoEditable,
    int Version,
    IReadOnlyList<TramoCalendarioDto> Tramos,
    IReadOnlyList<DesembolsoCalendarioDto> Desembolsos);

internal static class CalendarioDesembolsosMapper
{
    public static CalendarioDesembolsosDto Mapear(
        Beca beca,
        ReferenciasCalendarioDto? referencias,
        ActorActual? actor)
    {
        var programaConfigurado = referencias is
        {
            MontoPorPeriodoPrograma: > 0m,
            ModalidadPrograma: not null
        };

        var motivoNoEditable = ResolverMotivoNoEditable(beca.Estado, programaConfigurado);
        var puedeEditar =
            PoliticaAutorizacionCalendarioDesembolsos.EsFinanzasAutorizado(actor, beca.ProgramaId) &&
            programaConfigurado &&
            beca.Estado == EstadoBeca.Activa;

        var tramos = beca.Tramos
            .OrderBy(t => t.Periodo.Valor, StringComparer.Ordinal)
            .Select(t =>
            {
                var totalPeriodo = beca.Desembolsos
                    .Where(d => d.Periodo == t.Periodo && d.Estado != EstadoDesembolso.Cancelado)
                    .Sum(d => d.Monto.Cantidad);

                return new TramoCalendarioDto(
                    t.Periodo.Valor,
                    t.MontoAprobado.Cantidad,
                    totalPeriodo,
                    t.MontoAprobado.Moneda,
                    t.Origen.ToString());
            })
            .ToArray();

        var desembolsos = beca.Desembolsos
            .OrderBy(d => d.Periodo.Valor, StringComparer.Ordinal)
            .ThenBy(d => d.FechaPrevista)
            .ThenBy(d => d.Id)
            .Select(d =>
            {
                var destinatarioNombre = d.Destinatario == DestinatarioDesembolso.Universidad
                    ? (!string.IsNullOrWhiteSpace(referencias?.NombreUniversidad)
                        ? referencias.NombreUniversidad
                        : "Universidad")
                    : (!string.IsNullOrWhiteSpace(referencias?.NombreBecario)
                        ? referencias.NombreBecario
                        : "Becario");

                return new DesembolsoCalendarioDto(
                    d.Id,
                    d.Periodo.Valor,
                    d.FechaPrevista,
                    d.Monto.Cantidad,
                    d.Monto.Moneda,
                    d.Destinatario.ToString(),
                    destinatarioNombre,
                    d.Estado.ToString());
            })
            .ToArray();

        return new CalendarioDesembolsosDto(
            beca.Id,
            beca.PostulanteId,
            beca.ProgramaId,
            beca.Estado.ToString(),
            referencias?.ModalidadPrograma?.ToString(),
            referencias?.MontoPorPeriodoPrograma,
            programaConfigurado,
            puedeEditar,
            motivoNoEditable,
            beca.Version,
            tramos,
            desembolsos);
    }

    private static string? ResolverMotivoNoEditable(EstadoBeca estado, bool programaConfigurado)
    {
        if (!programaConfigurado)
        {
            return MensajesBeca.ProgramaSinMontoNiModalidad;
        }

        return estado switch
        {
            EstadoBeca.Activa => null,
            EstadoBeca.Suspendida => MensajesBeca.DesembolsosEnPausa,
            EstadoBeca.Revocada => MensajesBeca.DesembolsosBecaRevocada,
            EstadoBeca.Concluida => MensajesBeca.DesembolsosBecaConcluida,
            EstadoBeca.Inactiva => MensajesBeca.DesembolsosBecaInactiva,
            _ => MensajesBeca.BecaAunNoActiva
        };
    }
}
