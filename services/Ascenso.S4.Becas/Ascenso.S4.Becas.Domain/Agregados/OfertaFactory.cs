using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Fábrica de dominio OfertaFactory (DDD_v3.3 §17, HU-15.1, RF-15).
/// Garantiza que toda oferta emitida nazca con condiciones de permanencia, referencia privada de carta
/// y una fecha límite vigente en UTC-4.
/// </summary>
public static class OfertaFactory
{
    public static Oferta Emitir(
        Guid ofertaId,
        Guid postulacionId,
        Guid postulanteId,
        Guid programaId,
        Guid universidadId,
        Guid cicloId,
        Guid reservaId,
        CodigoPeriodo periodo,
        Dinero montoPorPeriodo,
        int duracionPeriodos,
        bool exigeCompromiso,
        CondicionesPermanencia? condiciones,
        FechaLimite fechaLimite,
        ReferenciaArchivo? carta,
        DateTimeOffset ahoraUtc)
    {
        if (condiciones is null)
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaSinCondiciones, "PROGRAMA_SIN_CONDICIONES");
        }

        if (carta is null)
        {
            throw new ExcepcionDeDominio(MensajesOferta.CartaNoGuardada, "CARTA_NO_GUARDADA");
        }

        ArgumentNullException.ThrowIfNull(fechaLimite);

        if (fechaLimite.Vencida(ahoraUtc))
        {
            throw new ExcepcionDeDominio(
                "La fecha límite de aceptación de la oferta ya está vencida.",
                "FECHA_LIMITE_VENCIDA");
        }

        var oferta = new Oferta(
            ofertaId,
            postulacionId,
            postulanteId,
            programaId,
            universidadId,
            cicloId,
            reservaId,
            periodo,
            montoPorPeriodo,
            duracionPeriodos,
            exigeCompromiso,
            condiciones,
            fechaLimite,
            carta.RutaFirebase,
            EstadoOferta.Pendiente);

        oferta.RegistrarEmision(ahoraUtc);
        return oferta;
    }
}
