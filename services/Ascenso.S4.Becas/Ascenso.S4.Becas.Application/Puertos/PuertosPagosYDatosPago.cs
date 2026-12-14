using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Estado proyectado localmente en s4_becas del presupuesto aprobado del programa y su acumulado pagado (HU-20.1 E5).
/// </summary>
public sealed record EstadoPresupuestoProgramaDto(
    decimal? PresupuestoAprobado,
    decimal TotalDesembolsadoPrograma,
    string Moneda);

/// <summary>
/// Puerto de consulta de presupuesto aprobado por programa para validar desembolsos dentro de la transacción de S4 sin leer el schema de S2 (ADR-05).
/// </summary>
public interface IConsultaPresupuestoProgramaDesembolso
{
    Task<EstadoPresupuestoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>
/// Abstracción de cifrado en reposo del número de cuenta bancaria del becario (pendiente técnico D5, ADR-18, DDD-13).
/// </summary>
public interface ICifradorDatosPago
{
    NumeroCuentaCifrado Cifrar(string numeroCuentaPlano);

    string Descifrar(NumeroCuentaCifrado cifrado);
}

/// <summary>
/// Política de autorización para datos de pago (HU-20.3 FA-4, Escenarios 6, 9 y 10):
/// solo el becario titular registra o modifica sus datos; solo el titular o FINANZAS autorizado consulta (siempre enmascarado).
/// </summary>
public static class PoliticaAutorizacionDatosPago
{
    public static void ExigirTitularParaModificar(ActorActual? actor, Guid postulanteId, string? cedulaBecario)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        if (!PoliticaAutorizacionCalendarioDesembolsos.EsBecarioTitular(actor, postulanteId, cedulaBecario))
        {
            if (PoliticaAutorizacionCalendarioDesembolsos.EsFinanzasAutorizado(actor, Guid.Empty) ||
                string.Equals((actor!.Rol ?? string.Empty).Trim(), PoliticaAutorizacionCalendarioDesembolsos.RolFinanzas, StringComparison.OrdinalIgnoreCase))
            {
                throw new ExcepcionDeDominio(MensajesBeca.SoloTitularModificaDatosPago, "SOLO_TITULAR_MODIFICA_DATOS_PAGO");
            }

            throw new ExcepcionDeDominio(MensajesBeca.AccesoDenegadoDatosPago, "ACCESO_DENEGADO_DATOS_PAGO");
        }
    }

    public static bool ExigirAutorizadoParaConsultar(
        ActorActual? actor,
        Guid programaId,
        Guid postulanteId,
        string? cedulaBecario)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        var esTitular = PoliticaAutorizacionCalendarioDesembolsos.EsBecarioTitular(actor, postulanteId, cedulaBecario);
        if (esTitular)
        {
            return true;
        }

        if (PoliticaAutorizacionCalendarioDesembolsos.EsFinanzasAutorizado(actor, programaId))
        {
            return false;
        }

        throw new ExcepcionDeDominio(MensajesBeca.AccesoDenegadoDatosPago, "ACCESO_DENEGADO_DATOS_PAGO");
    }
}
