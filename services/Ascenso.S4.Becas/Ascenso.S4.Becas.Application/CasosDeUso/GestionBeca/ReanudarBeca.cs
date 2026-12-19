using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>Reanudar una beca suspendida con justificación (HU-21.2).</summary>
public sealed record ReanudarBecaCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? Justificacion,
    Guid? CorrelationId = null) : IRequest<OperacionBecaConfirmada>;

/// <summary>
/// Handler delgado: carga la beca, autoriza, invoca <see cref="Beca.Reanudar"/> y confirma en una transacción
/// la beca, el <see cref="RegistroDecision"/> REANUDACION y <c>BecaActivada.v1</c> (ADR-12, ADR-13).
/// Ante una reanudación simultánea, el segundo coordinador ve que la beca ya no está suspendida (HU-21.2 E6).
/// </summary>
public sealed class ReanudarBecaHandler(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj,
    IOfertaRepository? ofertas = null) : IRequestHandler<ReanudarBecaCommand, OperacionBecaConfirmada>
{
    public const string NombreEventoIntegracion = "BecaActivada.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OperacionBecaConfirmada> Handle(ReanudarBecaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = GestionBecaComun.ResolverCorrelationId(request.CorrelationId);
        var estadoAnterior = beca.Estado;

        var suspensionCerrada = beca.Reanudar(request.Justificacion, ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.REANUDACION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            request.Justificacion,
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(new { suspensionId = suspensionCerrada?.Id }, JsonOptions));

        var codigoPeriodo = beca.Tramos
            .Select(t => t.Periodo.Valor)
            .OrderBy(p => p, StringComparer.Ordinal)
            .LastOrDefault() ?? string.Empty;

        // RF-34: S6 enlaza la beca con la copia de su postulación (HU-34.1).
        var postulacionId = ofertas is null
            ? null
            : (await ofertas.ObtenerPorIdAsync(beca.OfertaId, cancellationToken))?.PostulacionId;

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaActivadaV1(beca.Id, beca.PostulanteId, beca.ProgramaId, codigoPeriodo, beca.UniversidadId, postulacionId),
            correlationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            // Otro coordinador confirmó primero la reanudación (HU-21.2 Escenario 6).
            throw new ExcepcionDeDominio(MensajesBeca.BecaYaNoSuspendida, "BECA_NO_SUSPENDIDA");
        }

        beca.LimpiarEventos();

        return new OperacionBecaConfirmada(beca.Id, beca.Estado.ToString(), correlationId, beca.Version);
    }
}
