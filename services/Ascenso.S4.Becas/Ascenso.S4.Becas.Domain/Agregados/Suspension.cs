using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Tipo de suspensión de una beca (DDD_v3.3 §11b). La pausa (RF-27) también deja la beca en
/// <see cref="EstadoBeca.Suspendida"/>, pero solo se reactiva tras verificar el estatus académico (HU-27.2).
/// </summary>
public enum TipoSuspension
{
    Suspension,
    Pausa
}

/// <summary>
/// Suspensión o pausa registrada dentro del agregado <see cref="Beca"/> (DDD_v3.3 §11b, RF-21).
/// Una suspensión cerrada conserva su motivo y su fecha de revisión: solo se le asigna el fin (HU-21.2, HU-35.1).
/// </summary>
public sealed class Suspension : Entidad<Guid>
{
    public TipoSuspension Tipo { get; private set; }
    public Justificacion Motivo { get; private set; } = null!;
    public string AccionRequerida { get; private set; } = string.Empty;

    /// <summary>Fecha de revisión en UTC-4. Nula significa suspensión indefinida (HU-21.1).</summary>
    public DateOnly? FechaRevision { get; private set; }

    public DateTimeOffset InicioUtc { get; private set; }
    public DateTimeOffset? FinUtc { get; private set; }
    public DateTimeOffset? AvisoRevisionEnviadoUtc { get; private set; }

    public bool EsIndefinida => FechaRevision is null;
    public bool EstaVigente => FinUtc is null;

    private Suspension()
    {
    }

    public Suspension(
        Guid id,
        TipoSuspension tipo,
        Justificacion motivo,
        string? accionRequerida,
        DateOnly? fechaRevision,
        DateTimeOffset inicioUtc)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la suspensión es obligatorio.", "SUSPENSION_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(motivo);

        var accion = (accionRequerida ?? string.Empty).Trim();
        if (tipo == TipoSuspension.Suspension && accion.Length == 0)
        {
            throw new ExcepcionDeDominio(MensajesBeca.AccionRequeridaObligatoria, "ACCION_REQUERIDA_OBLIGATORIA");
        }

        Tipo = tipo;
        Motivo = motivo;
        AccionRequerida = accion;
        FechaRevision = fechaRevision;
        InicioUtc = inicioUtc;
    }

    /// <summary>
    /// Indica si ya comenzó, en UTC-4, el día de la fecha de revisión (HU-21.3 Escenario 5, R20).
    /// </summary>
    public bool RevisionAlcanzada(DateTimeOffset ahoraUtc) =>
        FechaRevision is { } fecha && ahoraUtc >= RelojSistemaCaracas.InicioDeDiaCaracas(fecha);

    internal void Cerrar(DateTimeOffset finUtc)
    {
        FinUtc = finUtc;
    }

    internal void MarcarAvisoRevisionEnviado(DateTimeOffset enviadoUtc)
    {
        AvisoRevisionEnviadoUtc = enviadoUtc;
    }
}
