using System.Text.Json;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;

/// <summary>
/// Primer registro o modificación de datos de pago del becario titular con OTP (HU-20.3).
/// </summary>
public sealed record GuardarDatosPagoCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? Titular,
    string? CedulaTitular,
    string? Banco,
    string? TipoCuenta,
    string? NumeroCuenta,
    string? TelefonoPagoMovil,
    string? BancoPagoMovil,
    Guid ChallengeId,
    string? Codigo,
    Guid OperationId) : IRequest<DatosPagoDto>;

public sealed class GuardarDatosPagoHandler(
    IBecaRepository becas,
    IDatosPagoRepository datosPagoRepo,
    IReferenciaPersonasBeca personas,
    ICifradorDatosPago cifrador,
    IValidadorOtp validadorOtp,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
    : IRequestHandler<GuardarDatosPagoCommand, DatosPagoDto>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DatosPagoDto> Handle(GuardarDatosPagoCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(becas, request.BecaId, cancellationToken);
        var cedulaBecario = await personas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);

        PoliticaAutorizacionDatosPago.ExigirTitularParaModificar(request.Actor, beca.PostulanteId, cedulaBecario);

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(RevocarBecaHandler.MensajeOperacionObligatoria, "OPERATION_ID_INVALIDO");
        }

        var existente = await datosPagoRepo.ObtenerPorBecarioAsync(beca.PostulanteId, cancellationToken);
        if (existente is not null &&
            await becas.ExisteDecisionConOperacionAsync(
                TipoDecision.DATOS_PAGO_MODIFICADOS,
                TipoSujeto.DATOS_PAGO,
                existente.Id,
                request.OperationId,
                cancellationToken))
        {
            return DatosPagoMapper.Mapear(
                existente,
                beca.Id,
                beca.Estado is not (EstadoBeca.Revocada or EstadoBeca.Concluida),
                Domain.Agregados.DatosPago.MotivoNoModificable(beca.Estado));
        }

        // Prevalidar estado de la beca y campos antes de consumir OTP en S1 (R42).
        Domain.Agregados.DatosPago.ValidarEstadoBecaParaModificar(beca.Estado);
        ValidarCamposBasicos(request);

        var cedulaTitular = new Cedula(request.CedulaTitular ?? cedulaBecario ?? string.Empty);

        if (request.ChallengeId == Guid.Empty || string.IsNullOrWhiteSpace(request.Codigo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.CodigoDatosPagoNoValido, ErroresOtp.CodigoInvalido);
        }

        var actor = request.Actor!;
        try
        {
            await validadorOtp.ValidarYConsumirAsync(
                actor.UsuarioId,
                TipoOperacionSensible.MODIFICAR_DATOS_PAGO,
                request.BecaId,
                request.ChallengeId,
                request.Codigo.Trim(),
                request.OperationId,
                cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (ex.Codigo == ErroresOtp.CodigoInvalido)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CodigoDatosPagoNoValido, ErroresOtp.CodigoInvalido);
        }

        var numeroLimpio = (request.NumeroCuenta ?? string.Empty).Trim().Replace(" ", string.Empty).Replace("-", string.Empty);
        var numeroCifrado = cifrador.Cifrar(numeroLimpio);
        var cuenta = new CuentaBancaria(
            request.Titular,
            cedulaTitular,
            request.Banco,
            request.TipoCuenta,
            numeroCifrado,
            request.TelefonoPagoMovil,
            request.BancoPagoMovil);

        var actorNombre = DestinatarioPagoHelper.NombreActor(actor);
        var ahoraUtc = reloj.AhoraUtc;
        var esPrimerRegistro = existente is null;
        string? cuentaAnteriorEnmascarada = existente?.Cuenta.Numero.Enmascarado();

        Domain.Agregados.DatosPago datosPago;
        if (esPrimerRegistro)
        {
            datosPago = Domain.Agregados.DatosPago.Registrar(
                Guid.NewGuid(),
                beca.PostulanteId,
                cuenta,
                actor.UsuarioId,
                actorNombre,
                ahoraUtc);
            await datosPagoRepo.AgregarAsync(datosPago, cancellationToken);
        }
        else
        {
            datosPago = existente!;
            datosPago.Cambiar(cuenta, actor.UsuarioId, actorNombre, ahoraUtc);
        }

        var registro = RegistroDecision.Crear(
            TipoDecision.DATOS_PAGO_MODIFICADOS,
            SujetoRef.DesdeGuid(TipoSujeto.DATOS_PAGO, datosPago.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            esPrimerRegistro
                ? $"Primer registro de datos de pago ({cuenta.Numero.Enmascarado()})"
                : $"Modificación de datos de pago ({cuenta.Numero.Enmascarado()})",
            GestionBecaComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: cuentaAnteriorEnmascarada,
            estadoNuevo: cuenta.Numero.Enmascarado(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    becaId = beca.Id,
                    datosPagoId = datosPago.Id,
                    banco = cuenta.Banco,
                    tipoCuenta = cuenta.TipoCuenta,
                    numeroCuentaEnmascarado = cuenta.Numero.Enmascarado(),
                    primerRegistro = esPrimerRegistro,
                    autorNombre = actorNombre
                },
                JsonOptions));

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [], cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            throw new ExcepcionDeDominio(
                "Los datos de pago fueron modificados concurrentemente. Solicita un código nuevo e inténtalo otra vez.",
                "CONCURRENCIA_DATOS_PAGO");
        }

        datosPago.LimpiarEventos();
        return DatosPagoMapper.Mapear(datosPago, beca.Id, puedeModificar: true);
    }

    private static void ValidarCamposBasicos(GuardarDatosPagoCommand request)
    {
        if (string.IsNullOrWhiteSpace(request.Titular))
        {
            throw new ExcepcionDeDominio("El titular de la cuenta es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (string.IsNullOrWhiteSpace(request.Banco))
        {
            throw new ExcepcionDeDominio("El banco es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        if (string.IsNullOrWhiteSpace(request.TipoCuenta))
        {
            throw new ExcepcionDeDominio("El tipo de cuenta es obligatorio.", "DATOS_PAGO_INVALIDOS");
        }

        var numeroLimpio = (request.NumeroCuenta ?? string.Empty).Trim().Replace(" ", string.Empty).Replace("-", string.Empty);
        if (numeroLimpio.Length < 4)
        {
            throw new ExcepcionDeDominio(
                "El número de cuenta debe tener al menos 4 caracteres.",
                "DATOS_PAGO_INVALIDOS");
        }
    }
}
