using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

/// <summary>
/// Agregado PlazoReporte (DDD_v3.3 §12, §986): fecha límite de entrega de reportes académicos de un programa
/// en un periodo académico (HU-24.1 Escenario 7). Un único plazo por programa y periodo; la unicidad la protege
/// la aplicación y un índice único en la base de datos.
/// </summary>
public sealed class PlazoReporte : RaizDeAgregado<Guid>
{
    public Guid ProgramaId { get; private set; }
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public FechaLimite FechaLimite { get; private set; } = null!;

    private PlazoReporte()
    {
    }

    private PlazoReporte(Guid id, Guid programaId, CodigoPeriodo periodo, FechaLimite fechaLimite)
        : base(id)
    {
        ProgramaId = programaId;
        Periodo = periodo;
        FechaLimite = fechaLimite;
    }

    /// <summary>Registra la fecha límite de entrega de reportes del programa para el periodo (HU-24.1 E7).</summary>
    public static PlazoReporte Registrar(Guid id, Guid programaId, CodigoPeriodo periodo, DateOnly fechaLimite)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del plazo es obligatorio.", "PLAZO_ID_INVALIDO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del programa es obligatorio.", "PROGRAMA_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);

        if (fechaLimite == default)
        {
            throw new ExcepcionDeDominio("La fecha límite de reportes es obligatoria.", "FECHA_LIMITE_OBLIGATORIA");
        }

        return new PlazoReporte(id, programaId, periodo, new FechaLimite(fechaLimite));
    }

    /// <summary>
    /// Indica si un momento es posterior a la fecha límite: en UTC-4, el día límite se incluye hasta las 23:59
    /// (R20, D-7). Usa la única regla horaria del sistema (<see cref="ValueObjects.FechaLimite"/>).
    /// </summary>
    public bool Vencido(DateTimeOffset momento) => FechaLimite.Vencida(momento);
}
