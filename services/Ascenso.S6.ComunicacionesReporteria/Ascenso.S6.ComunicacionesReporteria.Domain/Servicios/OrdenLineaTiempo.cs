using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Orden cronológico estable de la línea de tiempo (HU-28.1; Anexo A «orden cronológico consistente»):
/// fecha ascendente, el otorgamiento antes que el resto en el mismo instante y, por último, el id del registro.
/// </summary>
public static class OrdenLineaTiempo
{
    public static IComparer<EventoLineaTiempo> Comparador { get; } = Comparer<EventoLineaTiempo>.Create(Comparar);

    public static IReadOnlyList<EventoLineaTiempo> Ordenar(IEnumerable<EventoLineaTiempo> eventos) =>
        Ordenar(eventos, descendente: false);

    /// <summary>
    /// Ordena en el sentido pedido. El descendente invierte el mismo orden total (fecha, rango de categoría e id):
    /// en un empate el otorgamiento queda después de la activación, coherente al leer la línea de tiempo al revés.
    /// </summary>
    public static IReadOnlyList<EventoLineaTiempo> Ordenar(IEnumerable<EventoLineaTiempo> eventos, bool descendente)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        return descendente
            ? eventos.OrderDescending(Comparador).ToArray()
            : eventos.Order(Comparador).ToArray();
    }

    public static int Comparar(EventoLineaTiempo? a, EventoLineaTiempo? b)
    {
        if (ReferenceEquals(a, b))
        {
            return 0;
        }

        if (a is null)
        {
            return -1;
        }

        if (b is null)
        {
            return 1;
        }

        var porFecha = a.OcurridoEnUtc.UtcDateTime.CompareTo(b.OcurridoEnUtc.UtcDateTime);
        if (porFecha != 0)
        {
            return porFecha;
        }

        var porRango = a.RangoCategoria.CompareTo(b.RangoCategoria);
        return porRango != 0 ? porRango : a.RegistroDecisionId.CompareTo(b.RegistroDecisionId);
    }

    /// <summary>Fecha del evento en la zona de negocio UTC-4 (R20, ADR-17).</summary>
    public static DateTimeOffset FechaNegocio(DateTimeOffset ocurridoEnUtc) =>
        RelojSistemaCaracas.ConvertirACaracas(ocurridoEnUtc);
}
