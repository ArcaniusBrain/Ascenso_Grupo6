using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>Entrada de un desembolso al definir o editar el calendario de un periodo (HU-19.1).</summary>
public sealed record EntradaDesembolsoDto(DateOnly FechaPrevista, decimal Monto, string? Moneda = null);

/// <summary>Pago individual asociado a un desembolso del calendario (RF-20: HU-20.1, HU-20.2).</summary>
public sealed record PagoDesembolsoDto(
    Guid Id,
    DateOnly Fecha,
    decimal Monto,
    string Moneda,
    string Metodo,
    string Destinatario,
    string Estado,
    string RegistradoPorNombre,
    DateTimeOffset RegistradoEnUtc,
    string? ConfirmadoPorNombre,
    DateTimeOffset? ConfirmadoEnUtc,
    string? TipoIncidencia,
    string? IncidenciaRegistradaPorNombre,
    DateTimeOffset? IncidenciaRegistradaEnUtc,
    string? DescripcionResolucion,
    Guid? PagoAnteriorId);

/// <summary>Desembolso individual visible en el calendario de una beca (RF-19, HU-19.1, RF-20).</summary>
public sealed record DesembolsoCalendarioDto(
    Guid Id,
    string CodigoPeriodo,
    DateOnly FechaPrevista,
    decimal Monto,
    string Moneda,
    string Destinatario,
    string DestinatarioNombre,
    string Estado,
    IReadOnlyList<PagoDesembolsoDto>? Pagos = null);

/// <summary>Respuesta al registrar un pago pendiente de confirmación OTP (HU-20.1 Escenario 1).</summary>
public sealed record PagoRegistradoRespuesta(
    Guid PagoId,
    Guid DesembolsoId,
    Guid BecaId,
    string Estado,
    decimal Monto,
    string Moneda,
    string Destinatario,
    DateOnly Fecha,
    int Version);

/// <summary>Respuesta al confirmar un pago con OTP (HU-20.1 Escenario 2).</summary>
public sealed record PagoConfirmadoRespuesta(
    Guid PagoId,
    Guid DesembolsoId,
    string Estado,
    int? Version = null);

/// <summary>Respuesta al marcar un desembolso confirmado como fallido o devuelto (HU-20.2 Escenario 1).</summary>
public sealed record IncidenciaRegistradaRespuesta(
    Guid DesembolsoId,
    string Estado,
    Guid OperationId,
    string? AutorNombre = null,
    DateTimeOffset? FechaIncidenciaUtc = null,
    int? Version = null);

/// <summary>Respuesta al resolver un desembolso con incidencia mediante nuevo pago y OTP (HU-20.2 Escenario 2).</summary>
public sealed record DesembolsoResueltoRespuesta(
    Guid DesembolsoId,
    Guid PagoId,
    string Estado,
    Guid OperationId,
    string? DescripcionResolucion = null,
    string? AutorNombre = null,
    DateTimeOffset? FechaResolucionUtc = null,
    int? Version = null);

internal static class DestinatarioPagoHelper
{
    public static DestinatarioDesembolso Parsear(string? valor)
    {
        var limpio = (valor ?? string.Empty).Trim();
        if (string.Equals(limpio, "Becario", StringComparison.OrdinalIgnoreCase))
        {
            return DestinatarioDesembolso.Becario;
        }

        if (string.Equals(limpio, "Universidad", StringComparison.OrdinalIgnoreCase))
        {
            return DestinatarioDesembolso.Universidad;
        }

        throw new ExcepcionDeDominio(
            "El destinatario del pago debe ser 'becario' o 'universidad'.",
            "DESTINATARIO_NO_COINCIDE_MODALIDAD");
    }

    public static string NombreActor(ActorActual actor) =>
        string.IsNullOrWhiteSpace(actor.Nombre) ? actor.UsuarioId.ToString("D") : actor.Nombre.Trim();
}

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

                var pagos = d.Pagos
                    .OrderBy(p => p.RegistradoEnUtc)
                    .ThenBy(p => p.PagoAnteriorId.HasValue)
                    .ThenBy(p => p.Id)
                    .Select(p => new PagoDesembolsoDto(
                        p.Id,
                        p.Fecha,
                        p.Monto.Cantidad,
                        p.Monto.Moneda,
                        p.Metodo,
                        p.Destinatario.ToString(),
                        p.Estado.ToString(),
                        p.RegistradoPorNombre,
                        p.RegistradoEnUtc,
                        p.ConfirmadoPorNombre,
                        p.ConfirmadoEnUtc,
                        p.TipoIncidencia?.ToString(),
                        p.IncidenciaRegistradaPorNombre,
                        p.IncidenciaRegistradaEnUtc,
                        p.DescripcionResolucion,
                        p.PagoAnteriorId))
                    .ToArray();

                return new DesembolsoCalendarioDto(
                    d.Id,
                    d.Periodo.Valor,
                    d.FechaPrevista,
                    d.Monto.Cantidad,
                    d.Monto.Moneda,
                    d.Destinatario.ToString(),
                    destinatarioNombre,
                    d.Estado.ToString(),
                    pagos);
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
