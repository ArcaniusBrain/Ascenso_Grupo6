using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Fábrica del agregado <see cref="Beca"/> a partir de una <see cref="Oferta"/> aceptada (DDD_v3.3 §17, S10, HU-16.1).
/// </summary>
public static class BecaFactory
{
    public static Beca DesdeOferta(
        Guid becaId,
        Oferta oferta,
        Alcance alcance,
        ModalidadPago modalidad,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(oferta);

        if (oferta.Estado != EstadoOferta.Aceptada)
        {
            throw new ExcepcionDeDominio(
                "Solo puede crearse una beca a partir de una oferta aceptada.",
                "OFERTA_NO_ACEPTADA");
        }

        var primerTramo = new TramoBeca(
            Guid.NewGuid(),
            oferta.Periodo,
            oferta.Monto,
            OrigenTramo.Oferta);

        var beca = new Beca(
            becaId,
            oferta.PostulanteId,
            oferta.ProgramaId,
            oferta.Id,
            EstadoBeca.Otorgada,
            alcance,
            modalidad,
            [primerTramo],
            universidadId: oferta.UniversidadId,
            exigeCompromiso: oferta.ExigeCompromiso);

        // Supuesto S10: si el programa no exige compromiso, ejecuta la transición única Otorgada -> Activa.
        if (!oferta.ExigeCompromiso)
        {
            beca.Activar(ahoraUtc);
        }

        return beca;
    }
}
