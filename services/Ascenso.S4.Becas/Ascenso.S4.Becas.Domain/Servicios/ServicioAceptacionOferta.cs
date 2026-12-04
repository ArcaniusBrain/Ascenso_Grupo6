using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Servicios;

/// <summary>
/// Servicio de dominio puro para aceptar una oferta verificando la regla C2 sobre BeneficiosPersona
/// en la única excepción D-3 (DDD_v3.3 §11a, §16.4b).
/// </summary>
public sealed class ServicioAceptacionOferta
{
    public void Aceptar(
        Oferta oferta,
        BeneficiosPersona persona,
        Alcance alcancePrograma,
        Dinero topeMatricula,
        DateTimeOffset ahoraUtc,
        Guid nuevaBecaId)
    {
        ArgumentNullException.ThrowIfNull(oferta);
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentNullException.ThrowIfNull(topeMatricula);

        oferta.ValidarAceptable(ahoraUtc);

        var nuevoBeneficio = new BeneficioVigente(
            Guid.NewGuid(),
            nuevaBecaId,
            oferta.Id,
            oferta.ProgramaId,
            alcancePrograma,
            oferta.Periodo,
            oferta.Monto,
            cuentaComoActiva: true);

        persona.RegistrarAceptacion(nuevoBeneficio, topeMatricula);
        oferta.Aceptar(ahoraUtc);
    }
}
