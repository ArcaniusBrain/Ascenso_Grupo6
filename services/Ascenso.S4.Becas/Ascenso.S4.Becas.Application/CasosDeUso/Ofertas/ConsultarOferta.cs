using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>Consulta el detalle completo de una oferta emitida para titular o coordinador (HU-15.1 Escenarios 5 y 6).</summary>
public sealed record ConsultarOfertaQuery(
    ActorActual? Actor,
    Guid OfertaId) : IRequest<DetalleOfertaDto>;

public sealed class ConsultarOfertaHandler(
    IOfertaRepository ofertas,
    IRelojNegocio reloj) : IRequestHandler<ConsultarOfertaQuery, DetalleOfertaDto>
{
    public async Task<DetalleOfertaDto> Handle(ConsultarOfertaQuery request, CancellationToken cancellationToken)
    {
        var oferta = await OfertasComun.CargarOfertaAsync(ofertas, request.OfertaId, cancellationToken);

        if (!OfertasComun.PuedeConsultarOferta(request.Actor, oferta.PostulanteId, oferta.ProgramaId))
        {
            throw new ExcepcionDeDominio(MensajesOferta.AccesoDenegadoConsulta, "ACCESO_DENEGADO_OFERTA");
        }

        var ahoraUtc = reloj.AhoraUtc;
        var expirada = oferta.EstaExpirada(ahoraUtc);
        var esTitular = request.Actor!.UsuarioId == oferta.PostulanteId
            && (OfertasComun.TieneRol(request.Actor, "POSTULANTE") || OfertasComun.TieneRol(request.Actor, "BECARIO"));

        var estadoVisible = expirada && oferta.Estado == EstadoOferta.Pendiente
            ? nameof(EstadoOferta.Expirada)
            : oferta.Estado.ToString();

        var puedeResponder = !expirada && oferta.Estado == EstadoOferta.Pendiente && esTitular;
        string? mensajeEstado = expirada
            ? MensajesOferta.OfertaExpiradaConsulta(oferta.FechaLimite.Fecha)
            : null;

        return new DetalleOfertaDto(
            oferta.Id,
            oferta.PostulacionId,
            oferta.PostulanteId,
            oferta.ProgramaId,
            oferta.UniversidadId,
            oferta.CicloId,
            oferta.ReservaId,
            oferta.Periodo.Valor,
            oferta.Monto.Cantidad,
            oferta.MontoTotal.Cantidad,
            oferta.Monto.Moneda,
            oferta.DuracionPeriodos,
            oferta.ExigeCompromiso,
            new CondicionesOfertaDto(
                oferta.Condiciones.PromedioMinimo,
                oferta.Condiciones.HorasServicio,
                oferta.Condiciones.ReportesExigidos),
            oferta.FechaLimite.Fecha,
            oferta.CartaReferencia,
            estadoVisible,
            expirada,
            puedeResponder,
            mensajeEstado,
            oferta.Version);
    }
}
