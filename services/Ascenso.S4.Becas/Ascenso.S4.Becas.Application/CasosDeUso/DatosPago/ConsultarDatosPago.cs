using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;

/// <summary>
/// Consulta los datos de pago enmascarados de un becario (HU-20.3 Escenarios 6, 9 y 10).
/// Cuando consulta personal financiero, registra una entrada en la bitácora de lectura (DDD-12).
/// </summary>
public sealed record ConsultarDatosPagoQuery(
    ActorActual? Actor,
    Guid BecaId,
    string? Motivo = null) : IRequest<DatosPagoDto>;

public sealed class ConsultarDatosPagoHandler(
    IBecaRepository becas,
    IDatosPagoRepository datosPagoRepo,
    IReferenciaPersonasBeca personas,
    IRelojNegocio reloj)
    : IRequestHandler<ConsultarDatosPagoQuery, DatosPagoDto>
{
    public async Task<DatosPagoDto> Handle(ConsultarDatosPagoQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(becas, request.BecaId, cancellationToken);
        var cedula = await personas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);

        var esTitular = PoliticaAutorizacionDatosPago.ExigirAutorizadoParaConsultar(
            request.Actor,
            beca.ProgramaId,
            beca.PostulanteId,
            cedula);

        var datos = await datosPagoRepo.ObtenerPorBecarioAsync(beca.PostulanteId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El becario aún no tiene datos de pago registrados.",
                "DATOS_PAGO_NO_ENCONTRADOS");

        if (!esTitular)
        {
            var actor = request.Actor!;
            var consulta = datos.RegistrarConsulta(
                actor.UsuarioId,
                DestinatarioPagoHelper.NombreActor(actor),
                actor.Rol,
                request.Motivo ?? "Consulta financiera de datos de pago",
                reloj.AhoraUtc);

            await datosPagoRepo.AgregarConsultaAsync(consulta, cancellationToken);
        }

        var puedeModificar = esTitular && beca.Estado is not (EstadoBeca.Revocada or EstadoBeca.Concluida);
        return DatosPagoMapper.Mapear(
            datos,
            beca.Id,
            puedeModificar,
            Domain.Agregados.DatosPago.MotivoNoModificable(beca.Estado));
    }
}
