using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;

/// <summary>Registro de lectura auditable de los datos de pago (HU-20.3 Escenario 6, DDD-12).</summary>
public sealed record ConsultaDatosPagoDto(
    Guid Id,
    Guid UsuarioId,
    string UsuarioNombre,
    string Rol,
    string Motivo,
    DateTimeOffset ConsultadoEnUtc);

/// <summary>Vista segura (siempre enmascarada) de los datos de pago de un becario (HU-20.3).</summary>
public sealed record DatosPagoDto(
    Guid DatosPagoId,
    Guid BecaId,
    Guid BecarioId,
    string Titular,
    string CedulaTitular,
    string Banco,
    string TipoCuenta,
    string NumeroCuentaEnmascarado,
    string? TelefonoPagoMovil,
    string? BancoPagoMovil,
    Guid UltimaActualizacionPorUsuarioId,
    string UltimaActualizacionPorNombre,
    DateTimeOffset UltimaActualizacionEnUtc,
    bool PuedeModificar,
    int Version,
    IReadOnlyList<ConsultaDatosPagoDto> Consultas,
    string? MotivoNoModificable = null);

internal static class DatosPagoMapper
{
    public static DatosPagoDto Mapear(
        Domain.Agregados.DatosPago datos,
        Guid becaId,
        bool puedeModificar,
        string? motivoNoModificable = null)
    {
        var consultas = datos.Consultas
            .OrderBy(c => c.ConsultadoEnUtc)
            .ThenBy(c => c.Id)
            .Select(c => new ConsultaDatosPagoDto(
                c.Id,
                c.UsuarioId,
                c.UsuarioNombre,
                c.Rol,
                c.Motivo,
                c.ConsultadoEnUtc))
            .ToArray();

        return new DatosPagoDto(
            datos.Id,
            becaId,
            datos.BecarioId,
            datos.Cuenta.Titular,
            datos.Cuenta.CedulaTitular.Numero,
            datos.Cuenta.Banco,
            datos.Cuenta.TipoCuenta,
            datos.Cuenta.Numero.Enmascarado(),
            datos.Cuenta.TelefonoPagoMovil,
            datos.Cuenta.BancoPagoMovil,
            datos.UltimaActualizacionPorUsuarioId,
            datos.UltimaActualizacionPorNombre,
            datos.UltimaActualizacionEnUtc,
            puedeModificar,
            datos.Version,
            consultas,
            motivoNoModificable);
    }
}
