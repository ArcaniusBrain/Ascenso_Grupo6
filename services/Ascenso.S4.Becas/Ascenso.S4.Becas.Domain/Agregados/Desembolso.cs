using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Desembolso programado dentro del calendario del agregado <see cref="Beca"/> (DDD_v3.3 §11b, §15.4, RF-19).
/// </summary>
public sealed class Desembolso : Entidad<Guid>
{
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public DateOnly FechaPrevista { get; private set; }
    public Dinero Monto { get; private set; } = null!;
    public DestinatarioDesembolso Destinatario { get; private set; }
    public EstadoDesembolso Estado { get; private set; }

    private Desembolso()
    {
    }

    public Desembolso(
        Guid id,
        CodigoPeriodo periodo,
        DateOnly fechaPrevista,
        Dinero monto,
        DestinatarioDesembolso destinatario,
        EstadoDesembolso estado = EstadoDesembolso.Programado)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del desembolso es obligatorio.", "DESEMBOLSO_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(monto);

        if (monto.Cantidad <= 0m)
        {
            throw new ExcepcionDeDominio(MensajesBeca.MontoDesembolsoPositivo, "DESEMBOLSO_MONTO_INVALIDO");
        }

        Periodo = periodo;
        FechaPrevista = fechaPrevista;
        Monto = monto;
        Destinatario = destinatario;
        Estado = estado;
    }

    internal void Aplazar()
    {
        if (Estado == EstadoDesembolso.Programado)
        {
            Estado = EstadoDesembolso.Aplazado;
        }
    }

    internal void ReprogramarTrasReanudacion()
    {
        if (Estado == EstadoDesembolso.Aplazado)
        {
            Estado = EstadoDesembolso.Programado;
        }
    }

    internal void Cancelar()
    {
        if (Estado is EstadoDesembolso.Programado or EstadoDesembolso.Aplazado or EstadoDesembolso.ConIncidencia)
        {
            Estado = EstadoDesembolso.Cancelado;
        }
    }
}

/// <summary>
/// Entrada de programación de un desembolso dentro de un periodo (RF-19, HU-19.1).
/// </summary>
public sealed record EntradaDesembolsoProgramado(DateOnly FechaPrevista, Dinero Monto);
