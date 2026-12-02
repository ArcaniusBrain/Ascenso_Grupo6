using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.GestionBeca;

/// <summary>
/// Validación y consumo atómico del código de un solo uso en S1 (llamada síncrona S4 → S1 n.º 3 de la lista cerrada,
/// ADR-02, ADR-10, SEGURIDAD_INTERSERVICIOS §OTP). S4 no solicita desafíos: los pide la interfaz directamente a S1.
/// Si el código no se consume, lanza <see cref="ExcepcionDeDominio"/> con los códigos de <see cref="ErroresOtp"/>.
/// </summary>
public interface IValidadorOtp
{
    Task ValidarYConsumirAsync(
        Guid usuarioId,
        TipoOperacionSensible operacion,
        Guid recursoId,
        Guid challengeId,
        string codigo,
        Guid operationId,
        CancellationToken ct = default);
}

/// <summary>Errores del código de un solo uso que S4 expone al usuario (HU-22.1 FA-1 y FA-7).</summary>
public static class ErroresOtp
{
    public const string CodigoInvalido = "OTP_INVALIDO";
    public const string CodigoBloqueado = "OTP_BLOQUEADO";
    public const string CodigoNoDisponible = "OTP_NO_DISPONIBLE";

    public const string MensajeBloqueoPorDefecto =
        "Superaste los 3 intentos fallidos para esta operación. Debes esperar 1 hora antes de volver a intentarlo.";

    /// <summary>Código incorrecto, ya usado o expirado: mensaje literal de HU-22.1.</summary>
    public static ExcepcionDeDominio Invalido() => new(MensajesBeca.CodigoRevocacionNoValido, CodigoInvalido);

    /// <summary>Tercer intento fallido: S1 bloquea la operación durante 1 hora (R4a–R4f).</summary>
    public static ExcepcionDeDominio Bloqueado(string? mensajeS1 = null) =>
        new(string.IsNullOrWhiteSpace(mensajeS1) ? MensajeBloqueoPorDefecto : mensajeS1, CodigoBloqueado);

    /// <summary>S1 no respondió o no está configurado: fail closed, la beca no cambia.</summary>
    public static ExcepcionDeDominio NoDisponible() => new(MensajesBeca.VerificacionCodigoNoDisponible, CodigoNoDisponible);
}
