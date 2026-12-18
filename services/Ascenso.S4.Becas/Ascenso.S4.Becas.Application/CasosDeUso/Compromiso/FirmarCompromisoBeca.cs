using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;

/// <summary>Aceptar electrónicamente el compromiso del becario para activar la beca (HU-17.2, sin OTP).</summary>
public sealed record FirmarCompromisoBecaCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid? CorrelationId = null) : IRequest<CompromisoFirmadoDto>;

/// <summary>
/// Handler delgado: valida que el actor sea exclusivamente el becario titular (nunca coordinador ni tercero),
/// invoca <see cref="Beca.FirmarCompromiso"/> y persiste en una transacción la beca activada,
/// el <see cref="RegistroDecision"/> <c>COMPROMISO_FIRMADO</c> (RF-35) y <c>BecaActivada.v1</c> (DDD §11b, PR #19).
/// </summary>
public sealed class FirmarCompromisoBecaHandler(
    IBecaRepository repositorio,
    IConsultaCompromisoPrograma consultaPrograma,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj,
    IOfertaRepository? ofertas = null)
    : IRequestHandler<FirmarCompromisoBecaCommand, CompromisoFirmadoDto>
{
    public const string NombreEventoIntegracion = CrearBecaAlAceptar.EventoBecaActivada;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<CompromisoFirmadoDto> Handle(
        FirmarCompromisoBecaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);

        if (!CompromisoAutorizacion.EsTitularBecario(request.Actor, beca.PostulanteId))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.SoloTitularFirmaCompromiso,
                "SOLO_TITULAR_FIRMA_COMPROMISO");
        }

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = GestionBecaComun.ResolverCorrelationId(request.CorrelationId);
        var estadoAnterior = beca.Estado;

        var programa = await consultaPrograma.ObtenerAsync(beca.ProgramaId, cancellationToken);
        var condiciones = programa?.CondicionesCompromiso ?? string.Empty;

        beca.FirmarCompromiso(condiciones, ahoraUtc);

        var compromiso = beca.Compromiso!;
        var codigoPeriodo = beca.Tramos.FirstOrDefault()?.Periodo.Valor ?? string.Empty;

        var registro = RegistroDecision.Crear(
            TipoDecision.COMPROMISO_FIRMADO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            "Aceptación electrónica del compromiso de becario.",
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    condiciones = compromiso.Condiciones,
                    firmadoEnUtc = compromiso.FirmadoEnUtc,
                    codigoPeriodo,
                    universidadId = beca.UniversidadId
                },
                JsonOptions));

        // RF-34: S6 enlaza la beca con la copia de su postulación (HU-34.1).
        var postulacionId = ofertas is null
            ? null
            : (await ofertas.ObtenerPorIdAsync(beca.OfertaId, cancellationToken))?.PostulacionId;

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new BecaActivadaV1(
                beca.Id,
                beca.PostulanteId,
                beca.ProgramaId,
                codigoPeriodo,
                beca.UniversidadId,
                postulacionId),
            correlationId,
            ahoraUtc);

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        beca.LimpiarEventos();

        return new CompromisoFirmadoDto(
            beca.Id,
            beca.Estado.ToString(),
            compromiso.Condiciones,
            compromiso.FirmadoEnUtc,
            correlationId,
            beca.Version);
    }
}
