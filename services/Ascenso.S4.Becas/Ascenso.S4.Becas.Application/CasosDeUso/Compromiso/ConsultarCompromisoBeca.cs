using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;

/// <summary>Consulta el estado y las condiciones del compromiso de una beca (HU-17.2).</summary>
public sealed record ConsultarCompromisoBecaQuery(ActorActual? Actor, Guid BecaId) : IRequest<EstadoCompromisoBecaDto>;

/// <summary>
/// Permite consultar el compromiso únicamente al becario titular o al coordinador asignado al programa (RF-37, HU-17.2).
/// Si ya fue firmado, devuelve el texto inmutable aceptado al momento de la firma (HU-17.2 E8).
/// </summary>
public sealed class ConsultarCompromisoBecaHandler(
    IBecaRepository repositorio,
    IConsultaCompromisoPrograma consultaPrograma)
    : IRequestHandler<ConsultarCompromisoBecaQuery, EstadoCompromisoBecaDto>
{
    public async Task<EstadoCompromisoBecaDto> Handle(
        ConsultarCompromisoBecaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);

        var esTitular = CompromisoAutorizacion.EsTitularBecario(request.Actor, beca.PostulanteId);
        var esCoordinador = PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(request.Actor, beca.ProgramaId);
        if (!esTitular && !esCoordinador)
        {
            throw new ExcepcionDeDominio(
                PoliticaAutorizacionGestionBeca.MensajeConsultaDenegada,
                "ACCESO_DENEGADO_BECA");
        }

        string? condiciones = null;
        if (beca.Compromiso is not null)
        {
            condiciones = beca.Compromiso.Condiciones;
        }
        else if (beca.ExigeCompromiso)
        {
            var programa = await consultaPrograma.ObtenerAsync(beca.ProgramaId, cancellationToken);
            condiciones = programa?.CondicionesCompromiso;
        }

        var estadoCompromiso = !beca.ExigeCompromiso
            ? "NoExigido"
            : beca.Compromiso is not null
                ? "Firmado"
                : "Pendiente";

        return new EstadoCompromisoBecaDto(
            beca.Id,
            beca.PostulanteId,
            beca.ProgramaId,
            beca.Estado.ToString(),
            estadoCompromiso,
            beca.ExigeCompromiso,
            beca.CompromisoPendiente,
            beca.Compromiso is not null,
            condiciones,
            beca.Compromiso?.FirmadoEnUtc,
            beca.CompromisoPendiente && esTitular,
            beca.Version);
    }
}
