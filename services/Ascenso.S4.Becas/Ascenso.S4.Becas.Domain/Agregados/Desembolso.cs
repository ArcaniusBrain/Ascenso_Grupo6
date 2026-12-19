using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Desembolso programado dentro del calendario del agregado <see cref="Beca"/> (DDD_v3.3 §11b, §15.4, RF-19, RF-20).
/// </summary>
public sealed class Desembolso : Entidad<Guid>
{
    private readonly List<Pago> _pagos = [];

    public CodigoPeriodo Periodo { get; private set; } = null!;
    public DateOnly FechaPrevista { get; private set; }
    public Dinero Monto { get; private set; } = null!;
    public DestinatarioDesembolso Destinatario { get; private set; }
    public EstadoDesembolso Estado { get; private set; }
    public IReadOnlyCollection<Pago> Pagos => _pagos.AsReadOnly();

    private Desembolso()
    {
    }

    public Desembolso(
        Guid id,
        CodigoPeriodo periodo,
        DateOnly fechaPrevista,
        Dinero monto,
        DestinatarioDesembolso destinatario,
        EstadoDesembolso estado = EstadoDesembolso.Programado,
        IEnumerable<Pago>? pagos = null)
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

        if (pagos is not null)
        {
            _pagos.AddRange(pagos);
        }
    }

    internal Pago? ObtenerPagoPendiente(Guid? pagoId = null) =>
        pagoId is { } id && id != Guid.Empty
            ? _pagos.FirstOrDefault(p => p.Id == id)
            : _pagos.FirstOrDefault(p => p.Estado == EstadoPago.Registrado);

    internal Pago? ObtenerPagoConfirmadoVigente() =>
        _pagos.LastOrDefault(p => p.Estado == EstadoPago.Confirmado);

    internal Pago? ObtenerUltimoPagoConIncidencia() =>
        _pagos.LastOrDefault(p => p.Estado is EstadoPago.Fallido or EstadoPago.Devuelto);

    internal void AgregarPagoRegistrado(Pago pago)
    {
        ArgumentNullException.ThrowIfNull(pago);
        _pagos.Add(pago);
    }

    internal void ConfirmarPago(Pago pago, Guid actorUsuarioId, string? actorNombre, DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(pago);
        pago.Confirmar(actorUsuarioId, actorNombre, ahoraUtc);
        Estado = EstadoDesembolso.Pagado;
    }

    internal Pago MarcarIncidencia(
        TipoIncidenciaPago tipo,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc)
    {
        if (Estado == EstadoDesembolso.ConIncidencia)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.DesembolsoYaMarcadoIncidencia,
                "DESEMBOLSO_YA_MARCADO_INCIDENCIA");
        }

        var pagoConfirmado = ObtenerPagoConfirmadoVigente()
            ?? throw new ExcepcionDeDominio(
                "El desembolso no tiene un pago confirmado vigente para marcar como fallido o devuelto.",
                "PAGO_NO_CONFIRMADO");

        pagoConfirmado.MarcarIncidencia(tipo, actorUsuarioId, actorNombre, ahoraUtc);
        Estado = EstadoDesembolso.ConIncidencia;
        return pagoConfirmado;
    }

    internal void ResolverConNuevoPago(Pago nuevoPagoConfirmado)
    {
        ArgumentNullException.ThrowIfNull(nuevoPagoConfirmado);
        _pagos.Add(nuevoPagoConfirmado);
        Estado = EstadoDesembolso.Pagado;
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

    /// <summary>
    /// Reactivación tras pausa (HU-27.2): solo vuelve a <see cref="EstadoDesembolso.Programado"/> un desembolso aplazado
    /// cuya fecha prevista es igual o posterior a <paramref name="desde"/>. Los que vencieron durante la pausa siguen
    /// aplazados hasta que el cliente responda el Anexo B #12.
    /// </summary>
    internal void ReprogramarSiVenceDesde(DateOnly desde)
    {
        if (Estado == EstadoDesembolso.Aplazado && FechaPrevista >= desde)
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
