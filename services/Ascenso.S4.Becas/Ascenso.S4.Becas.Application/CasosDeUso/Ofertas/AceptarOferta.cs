using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.S4.Becas.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>Aceptar formalmente una oferta de beca (RF-16, HU-16.1, sin OTP).</summary>
public sealed record AceptarOfertaCommand(
    ActorActual? Actor,
    Guid OfertaId,
    Guid OperationId) : IRequest<ResultadoOperacionOferta>;

/// <summary>
/// Handler del flujo de aceptación de oferta (DDD_v3.3 §16.4b-c, excepción D-3):
/// 1) Transacción atómica Oferta + BeneficiosPersona + RegistroDecision + OfertaAceptada.v1.
/// 2) Transacción local idempotente CrearBecaAlAceptar con BecaFactory.DesdeOferta (y BecaActivada.v1 si !ExigeCompromiso).
/// </summary>
public sealed class AceptarOfertaHandler(
    IOfertaRepository ofertas,
    IBeneficiosPersonaRepository beneficiosRepo,
    IReferenciaProgramaOferta programasRepo,
    IConsultaCostoMatricula costosMatricula,
    IConsultaEstadoPostulacion estadoPostulacion,
    IBecaPorOfertaRepository becasPorOferta,
    IUnidadTrabajoOfertas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<AceptarOfertaCommand, ResultadoOperacionOferta>
{
    public const string EventoOfertaAceptada = "OfertaAceptada.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoOperacionOferta> Handle(AceptarOfertaCommand request, CancellationToken cancellationToken)
    {
        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de operación es obligatorio.", "OPERATION_ID_INVALIDO");
        }

        if (request.Actor is null || request.Actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        var oferta = await OfertasComun.CargarOfertaAsync(ofertas, request.OfertaId, cancellationToken);
        OfertasComun.ExigirTitular(request.Actor, oferta.PostulanteId);

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;

        // Idempotencia por operationId (HU-16.1 FA-5 / Escenario 7): misma operación devuelve éxito sin duplicar; otra rechaza.
        if (oferta.Estado == EstadoOferta.Aceptada)
        {
            var mismaOperacion = await ofertas.ExisteAceptacionConOperacionAsync(
                oferta.PostulacionId,
                request.OperationId,
                cancellationToken);

            if (!mismaOperacion)
            {
                throw new ExcepcionDeDominio(MensajesOferta.OfertaYaAceptada, "OFERTA_YA_ACEPTADA");
            }

            var programaExistente = await ObtenerProgramaAsync(oferta.ProgramaId, cancellationToken);
            var becaIdempotent = await CrearBecaAlAceptar.AsegurarAsync(
                becasPorOferta,
                unidadTrabajo,
                Guid.NewGuid(),
                oferta,
                programaExistente,
                request.OperationId,
                ahoraUtc,
                cancellationToken);

            return ArmarResultado(oferta, becaIdempotent, request.OperationId);
        }

        oferta.ValidarAceptable(ahoraUtc);

        if (!await estadoPostulacion.EstaEnEvaluacionAsync(oferta.PostulacionId, cancellationToken))
        {
            throw new ExcepcionDeDominio(MensajesOferta.OfertaNoDisponible, "OFERTA_NO_DISPONIBLE");
        }

        var programa = await ObtenerProgramaAsync(oferta.ProgramaId, cancellationToken);
        var topeMatricula = await costosMatricula.ObtenerTopeVigenteAsync(
            oferta.UniversidadId,
            oferta.Periodo.Valor,
            cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "No existe un costo de matrícula vigente configurado para validar el tope del periodo.",
                "COSTO_MATRICULA_NO_DISPONIBLE");

        var beneficios = await beneficiosRepo.ObtenerPorPostulanteAsync(oferta.PostulanteId, cancellationToken);
        if (beneficios is null)
        {
            beneficios = new BeneficiosPersona(Guid.NewGuid(), oferta.PostulanteId);
            beneficiosRepo.Agregar(beneficios);
        }

        var nuevaBecaId = Guid.NewGuid();
        var servicio = new ServicioAceptacionOferta();
        servicio.Aceptar(oferta, beneficios, programa.Alcance, topeMatricula, ahoraUtc, nuevaBecaId);

        var registro = RegistroDecision.Crear(
            TipoDecision.OFERTA_ACEPTADA,
            SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, oferta.PostulacionId),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            "Aceptación formal de la oferta de beca por el postulante titular.",
            OfertasComun.ServicioOrigen,
            request.OperationId,
            programaId: oferta.ProgramaId,
            propietarioUsuarioId: oferta.PostulanteId,
            estadoAnterior: EstadoOferta.Pendiente.ToString(),
            estadoNuevo: oferta.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    ofertaId = oferta.Id,
                    becaId = nuevaBecaId,
                    periodo = oferta.Periodo.Valor,
                    exigeCompromiso = oferta.ExigeCompromiso
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            EventoOfertaAceptada,
            SchemaVersion: 1,
            AggregateId: oferta.Id,
            Payload: new OfertaAceptadaV1(
                oferta.Id,
                oferta.ReservaId,
                oferta.PostulacionId,
                oferta.PostulanteId,
                oferta.ProgramaId,
                oferta.CicloId,
                oferta.Periodo.Valor,
                oferta.MontoTotal.Cantidad,
                oferta.Monto.Moneda),
            request.OperationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            throw new ExcepcionDeDominio(
                "Otra aceptación simultánea modificó los beneficios vigentes para evitar doble beneficio.",
                "CONCURRENCIA_OFERTA");
        }
        finally
        {
            oferta.LimpiarEventos();
            beneficios.LimpiarEventos();
        }

        var beca = await CrearBecaAlAceptar.AsegurarAsync(
            becasPorOferta,
            unidadTrabajo,
            nuevaBecaId,
            oferta,
            programa,
            request.OperationId,
            ahoraUtc,
            cancellationToken);

        return ArmarResultado(oferta, beca, request.OperationId);
    }

    private async Task<ReferenciaProgramaOfertaDto> ObtenerProgramaAsync(Guid programaId, CancellationToken ct) =>
        await programasRepo.ObtenerAsync(programaId, ct)
        ?? throw new ExcepcionDeDominio("No se encontró la referencia del programa en S4.", "PROGRAMA_NO_ENCONTRADO");

    private static ResultadoOperacionOferta ArmarResultado(Oferta oferta, Beca beca, Guid correlationId) =>
        new(
            oferta.Id,
            oferta.Estado.ToString(),
            correlationId,
            oferta.Version,
            beca.Id,
            beca.Estado.ToString(),
            oferta.ExigeCompromiso ? "Firmar compromiso" : null);
}

/// <summary>
/// Reacción local idempotente a <c>OfertaAceptada</c> (DDD_v3.3 §16.4c, S10):
/// crea la <see cref="Beca"/> en su propia transacción mediante <see cref="BecaFactory.DesdeOferta"/>.
/// </summary>
public static class CrearBecaAlAceptar
{
    public const string EventoBecaActivada = "BecaActivada.v1";

    public static async Task<Beca> AsegurarAsync(
        IBecaPorOfertaRepository becasPorOferta,
        IUnidadTrabajoOfertas unidadTrabajo,
        Guid nuevaBecaId,
        Oferta oferta,
        ReferenciaProgramaOfertaDto programa,
        Guid correlationId,
        DateTimeOffset ahoraUtc,
        CancellationToken ct = default)
    {
        var existente = await becasPorOferta.ObtenerPorOfertaIdAsync(oferta.Id, ct);
        if (existente is not null)
        {
            return existente;
        }

        var beca = BecaFactory.DesdeOferta(
            nuevaBecaId,
            oferta,
            programa.Alcance,
            programa.Modalidad,
            ahoraUtc);

        becasPorOferta.Agregar(beca);

        if (beca.Estado == EstadoBeca.Activa)
        {
            var registroActivacion = RegistroDecision.CrearAutomatica(
                TipoDecision.ACTIVACION,
                SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
                ahoraUtc,
                "Activación automática al aceptar una oferta cuyo programa no exige compromiso.",
                OfertasComun.ServicioOrigen,
                correlationId,
                programaId: beca.ProgramaId,
                propietarioUsuarioId: beca.PostulanteId,
                estadoAnterior: EstadoBeca.Otorgada.ToString(),
                estadoNuevo: EstadoBeca.Activa.ToString());

            var eventoActivacion = new EventoIntegracionSaliente(
                EventoBecaActivada,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new BecaActivadaV1(
                    beca.Id,
                    beca.PostulanteId,
                    beca.ProgramaId,
                    oferta.Periodo.Valor,
                    beca.UniversidadId,
                    oferta.PostulacionId),
                correlationId,
                ahoraUtc);

            await unidadTrabajo.ConfirmarDecisionAsync(registroActivacion, [eventoActivacion], ct);
        }
        else
        {
            await unidadTrabajo.ConfirmarAsync([], ct);
        }

        beca.LimpiarEventos();
        return beca;
    }
}
