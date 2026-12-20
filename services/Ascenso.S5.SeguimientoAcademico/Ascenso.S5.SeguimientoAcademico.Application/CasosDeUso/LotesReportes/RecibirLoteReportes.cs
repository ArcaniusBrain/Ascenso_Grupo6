using Ascenso.Contracts.Eventos;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;

/// <summary>Aceptación del envío: está guardado y se procesará después.</summary>
public sealed record LoteAceptadoDto(Guid LoteId, string Estado, int Recibidos);

/// <summary>La universidad envía por API uno o varios reportes de un periodo (HU-24.3).</summary>
public sealed record RecibirLoteReportesCommand(
    EmisorUniversidad? Emisor,
    Guid UniversidadId,
    Guid LoteId,
    string? CodigoPeriodo,
    IReadOnlyList<DatosFilaLote>? Reportes,
    Guid? CorrelationId = null) : IRequest<LoteAceptadoDto>;

/// <summary>
/// Comprueba la credencial y el convenio, guarda el envío con <c>LoteAcademicoRecibido.v1</c> en una transacción y
/// responde sin esperar al proceso (N7, design.md §2). Repetir el mismo envío devuelve la misma aceptación.
/// </summary>
public sealed class RecibirLoteReportesHandler(
    IConsultaUniversidades universidades,
    IAlmacenLotes lotes,
    IUnidadTrabajoSeguimiento unidadTrabajo,
    OpcionesLotes opciones,
    IRelojNegocio reloj) : IRequestHandler<RecibirLoteReportesCommand, LoteAceptadoDto>
{
    public const string NombreEvento = "LoteAcademicoRecibido.v1";

    /// <summary>Única vía del convenio que habilita el envío por API (DDD, ViaDatosAcademicos).</summary>
    public const string ViaApi = "API";

    public async Task<LoteAceptadoDto> Handle(RecibirLoteReportesCommand request, CancellationToken cancellationToken)
    {
        var emisor = PoliticaEmisorUniversidad.Exigir(request.Emisor, request.UniversidadId);

        var universidad = await universidades.ObtenerAsync(emisor.UniversidadId, cancellationToken);
        if (!string.Equals(universidad?.ViaDatosAcademicos, ViaApi, StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.ConvenioSinIntercambio, "CONVENIO_SIN_INTERCAMBIO");
        }

        if (string.IsNullOrWhiteSpace(request.CodigoPeriodo) || request.Reportes is null || request.Reportes.Any(r => r is null))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.LoteInvalido, "LOTE_INVALIDO");
        }

        if (request.Reportes.Count > opciones.MaximoFilas)
        {
            throw new ExcepcionDeDominio(
                $"El envío no puede superar los {opciones.MaximoFilas} reportes.",
                "LOTE_DEMASIADO_GRANDE");
        }

        var periodo = new CodigoPeriodo(request.CodigoPeriodo);
        if (await BuscarEnvioPrevioAsync(emisor, request, periodo, cancellationToken) is { } previo)
        {
            return previo;
        }

        var ahoraUtc = reloj.AhoraUtc;
        var lote = LoteReportes.Recibir(
            emisor.UniversidadId, request.LoteId, emisor.EmisorId, periodo, request.Reportes, ahoraUtc);
        var evento = new EventoIntegracionSaliente(
            NombreEvento,
            SchemaVersion: 1,
            AggregateId: lote.LoteId,
            Payload: new LoteAcademicoRecibidoV1(lote.UniversidadId, lote.LoteId, lote.RecibidoUtc),
            ConsultasComunes.ResolverCorrelationId(request.CorrelationId),
            ahoraUtc);

        try
        {
            await lotes.AgregarAsync(lote, cancellationToken);
            await unidadTrabajo.ConfirmarAsync([evento], cancellationToken);
        }
        catch (ExcepcionLoteDuplicado)
        {
            // Dos intentos simultáneos del mismo envío: decide el que ya se guardó.
            return await BuscarEnvioPrevioAsync(emisor, request, periodo, cancellationToken)
                ?? throw new ExcepcionLoteDuplicado();
        }

        return Aceptar(lote);
    }

    private async Task<LoteAceptadoDto?> BuscarEnvioPrevioAsync(
        EmisorUniversidad emisor,
        RecibirLoteReportesCommand request,
        CodigoPeriodo periodo,
        CancellationToken ct)
    {
        var previo = await lotes.ObtenerAsync(emisor.UniversidadId, request.LoteId, ct);
        if (previo is null)
        {
            return null;
        }

        return previo.EsElMismoEnvio(periodo, request.Reportes!) ? Aceptar(previo) : throw new ExcepcionLoteDuplicado();
    }

    private static LoteAceptadoDto Aceptar(LoteReportes lote) =>
        new(lote.LoteId, nameof(EstadoLote.ACEPTADO), lote.Recibidos);
}

/// <summary>La universidad de la credencial debe ser la de la URL (design.md §1).</summary>
internal static class PoliticaEmisorUniversidad
{
    public static EmisorUniversidad Exigir(EmisorUniversidad? emisor, Guid universidadId)
    {
        if (emisor is null || emisor.EmisorId == Guid.Empty || emisor.UniversidadId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere una credencial de universidad.", "NO_AUTENTICADO");
        }

        return emisor.UniversidadId == universidadId
            ? emisor
            : throw new ExcepcionDeDominio(MensajesSeguimiento.UniversidadNoAutorizada, "UNIVERSIDAD_NO_AUTORIZADA");
    }
}
