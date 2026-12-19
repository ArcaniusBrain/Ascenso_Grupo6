using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Pausas;

/// <summary>
/// El coordinador registra la verificación del estatus académico y, si es favorable, reactiva la beca en pausa
/// (HU-27.2 pasos 1–5). La información académica la muestra la interfaz desde S5; S4 no llama a S5 (ADR-02).
/// </summary>
public sealed record ReactivarTrasPausaCommand(
    ActorActual? Actor,
    Guid BecaId,
    ResultadoVerificacionAcademica? Verificacion,
    string? Justificacion,
    Guid? CorrelationId = null) : IRequest<OperacionBecaConfirmada>;

/// <summary>
/// Handler delgado: carga, autoriza al coordinador del programa, invoca <see cref="Beca.ReactivarTrasPausa"/> y confirma
/// el <see cref="RegistroDecision"/> REACTIVACION con su resultado (design.md §5). Con verificación favorable publica
/// <c>BecaActivada.v1</c>, igual que la reanudación (HU-21.2); con no favorable solo queda el registro (FA-2).
/// </summary>
public sealed class ReactivarTrasPausaHandler(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj,
    IOfertaRepository? ofertas = null) : IRequestHandler<ReactivarTrasPausaCommand, OperacionBecaConfirmada>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OperacionBecaConfirmada> Handle(ReactivarTrasPausaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = GestionBecaComun.ResolverCorrelationId(request.CorrelationId);
        var estadoAnterior = beca.Estado;
        var solicitante = beca.SolicitudesPausa
            .Where(s => s.SuspensionId == beca.SuspensionVigente?.Id)
            .Select(s => (Guid?)s.SolicitanteUsuarioId)
            .FirstOrDefault();

        var resultado = beca.ReactivarTrasPausa(request.Verificacion, request.Justificacion, ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.REACTIVACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            request.Justificacion,
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: solicitante,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new { resultado = PausasComun.NombreResultado(resultado.Resultado), suspensionId = resultado.Pausa.Id },
                JsonOptions));

        List<EventoIntegracionSaliente> eventos = [];
        if (resultado.Reactivada)
        {
            // RF-34: S6 enlaza la beca con la copia de su postulación (HU-34.1), igual que en la reanudación.
            var postulacionId = ofertas is null
                ? null
                : (await ofertas.ObtenerPorIdAsync(beca.OfertaId, cancellationToken))?.PostulacionId;

            eventos.Add(new EventoIntegracionSaliente(
                PausasComun.EventoBecaActivada,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new BecaActivadaV1(
                    beca.Id,
                    beca.PostulanteId,
                    beca.ProgramaId,
                    PausasComun.CodigoPeriodoVigente(beca),
                    beca.UniversidadId,
                    postulacionId),
                correlationId,
                ahoraUtc));
        }

        await unidadTrabajo.ConfirmarDecisionAsync(registro, eventos, cancellationToken);
        beca.LimpiarEventos();

        return new OperacionBecaConfirmada(beca.Id, beca.Estado.ToString(), correlationId, beca.Version);
    }
}
