using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>Suspender una beca activa (HU-21.1).</summary>
public sealed record SuspenderBecaCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? Motivo,
    string? AccionRequerida,
    DateOnly? FechaRevision,
    bool Indefinida,
    Guid? CorrelationId = null) : IRequest<OperacionBecaConfirmada>;

/// <summary>
/// Handler delgado: carga la beca, autoriza, invoca <see cref="Beca.Suspender"/> y confirma en una transacción
/// la beca, el <see cref="RegistroDecision"/> SUSPENSION y <c>BecaSuspendida.v1</c> (ADR-12, ADR-13).
/// </summary>
public sealed class SuspenderBecaHandler(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<SuspenderBecaCommand, OperacionBecaConfirmada>
{
    public const string NombreEventoIntegracion = "BecaSuspendida.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OperacionBecaConfirmada> Handle(SuspenderBecaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = GestionBecaComun.ResolverCorrelationId(request.CorrelationId);
        var estadoAnterior = beca.Estado;

        var suspension = beca.Suspender(
            request.Motivo,
            request.AccionRequerida,
            request.FechaRevision,
            request.Indefinida,
            ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.SUSPENSION,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            suspension.Motivo.Texto,
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    suspensionId = suspension.Id,
                    accionRequerida = suspension.AccionRequerida,
                    fechaRevision = suspension.FechaRevision,
                    indefinida = suspension.EsIndefinida
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaSuspendidaV1(
                beca.Id,
                beca.PostulanteId,
                beca.ProgramaId,
                GestionBecaComun.NombreTipo(suspension.Tipo),
                suspension.FechaRevision,
                suspension.Motivo.Texto,
                suspension.AccionRequerida),
            correlationId,
            ahoraUtc);

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        beca.LimpiarEventos();

        return new OperacionBecaConfirmada(beca.Id, beca.Estado.ToString(), correlationId, beca.Version);
    }
}
