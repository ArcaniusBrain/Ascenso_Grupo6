using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Pago efectivamente realizado contra un <see cref="Desembolso"/> del agregado <see cref="Beca"/>
/// (DDD_v3.3 §11b, §15.5, RF-20: HU-20.1, HU-20.2). Es inmutable tras marcarse como Fallido o Devuelto.
/// </summary>
public sealed class Pago : Entidad<Guid>
{
    public DateOnly Fecha { get; private set; }
    public Dinero Monto { get; private set; } = null!;
    public string Metodo { get; private set; } = string.Empty;
    public DestinatarioDesembolso Destinatario { get; private set; }
    public EstadoPago Estado { get; private set; }

    public Guid RegistradoPorUsuarioId { get; private set; }
    public string RegistradoPorNombre { get; private set; } = string.Empty;
    public DateTimeOffset RegistradoEnUtc { get; private set; }

    public Guid? ConfirmadoPorUsuarioId { get; private set; }
    public string? ConfirmadoPorNombre { get; private set; }
    public DateTimeOffset? ConfirmadoEnUtc { get; private set; }

    public TipoIncidenciaPago? TipoIncidencia { get; private set; }
    public Guid? IncidenciaRegistradaPorUsuarioId { get; private set; }
    public string? IncidenciaRegistradaPorNombre { get; private set; }
    public DateTimeOffset? IncidenciaRegistradaEnUtc { get; private set; }

    public string? DescripcionResolucion { get; private set; }
    public Guid? PagoAnteriorId { get; private set; }

    private Pago()
    {
    }

    public Pago(
        Guid id,
        DateOnly fecha,
        Dinero monto,
        string? metodo,
        DestinatarioDesembolso destinatario,
        Guid registradoPorUsuarioId,
        string? registradoPorNombre,
        DateTimeOffset registradoEnUtc,
        EstadoPago estado = EstadoPago.Registrado,
        Guid? confirmadoPorUsuarioId = null,
        string? confirmadoPorNombre = null,
        DateTimeOffset? confirmadoEnUtc = null,
        TipoIncidenciaPago? tipoIncidencia = null,
        Guid? incidenciaRegistradaPorUsuarioId = null,
        string? incidenciaRegistradaPorNombre = null,
        DateTimeOffset? incidenciaRegistradaEnUtc = null,
        string? descripcionResolucion = null,
        Guid? pagoAnteriorId = null)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del pago es obligatorio.", "PAGO_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(monto);
        if (monto.Cantidad <= 0m)
        {
            throw new ExcepcionDeDominio(MensajesBeca.MontoDesembolsoPositivo, "DESEMBOLSO_MONTO_INVALIDO");
        }

        if (string.IsNullOrWhiteSpace(metodo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.MetodoDesembolsoObligatorio, "METODO_DESEMBOLSO_OBLIGATORIO");
        }

        if (registradoPorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El usuario que registra el pago es obligatorio.", "USUARIO_PAGO_INVALIDO");
        }

        Fecha = fecha;
        Monto = monto;
        Metodo = metodo.Trim();
        Destinatario = destinatario;
        Estado = estado;
        RegistradoPorUsuarioId = registradoPorUsuarioId;
        RegistradoPorNombre = string.IsNullOrWhiteSpace(registradoPorNombre)
            ? registradoPorUsuarioId.ToString("D")
            : registradoPorNombre.Trim();
        RegistradoEnUtc = registradoEnUtc;
        ConfirmadoPorUsuarioId = confirmadoPorUsuarioId;
        ConfirmadoPorNombre = string.IsNullOrWhiteSpace(confirmadoPorNombre) ? null : confirmadoPorNombre.Trim();
        ConfirmadoEnUtc = confirmadoEnUtc;
        TipoIncidencia = tipoIncidencia;
        IncidenciaRegistradaPorUsuarioId = incidenciaRegistradaPorUsuarioId;
        IncidenciaRegistradaPorNombre = string.IsNullOrWhiteSpace(incidenciaRegistradaPorNombre)
            ? null
            : incidenciaRegistradaPorNombre.Trim();
        IncidenciaRegistradaEnUtc = incidenciaRegistradaEnUtc;
        DescripcionResolucion = string.IsNullOrWhiteSpace(descripcionResolucion) ? null : descripcionResolucion.Trim();
        PagoAnteriorId = pagoAnteriorId;
    }

    internal static Pago CrearResuelto(
        Guid id,
        DateOnly fecha,
        Dinero monto,
        string? metodo,
        DestinatarioDesembolso destinatario,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc,
        string? descripcionResolucion,
        Guid pagoAnteriorId)
    {
        if (string.IsNullOrWhiteSpace(descripcionResolucion))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.DescripcionResolucionObligatoria,
                "DESCRIPCION_RESOLUCION_OBLIGATORIA");
        }

        if (pagoAnteriorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El pago anterior con incidencia es obligatorio.", "PAGO_ANTERIOR_OBLIGATORIO");
        }

        var nombreNormalizado = string.IsNullOrWhiteSpace(actorNombre)
            ? actorUsuarioId.ToString("D")
            : actorNombre.Trim();

        return new Pago(
            id,
            fecha,
            monto,
            metodo,
            destinatario,
            actorUsuarioId,
            nombreNormalizado,
            ahoraUtc,
            EstadoPago.Confirmado,
            actorUsuarioId,
            nombreNormalizado,
            ahoraUtc,
            descripcionResolucion: descripcionResolucion.Trim(),
            pagoAnteriorId: pagoAnteriorId);
    }

    internal void Confirmar(Guid actorUsuarioId, string? actorNombre, DateTimeOffset ahoraUtc)
    {
        if (Estado == EstadoPago.Confirmado)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsoYaConfirmado, "DESEMBOLSO_YA_CONFIRMADO");
        }

        if (Estado != EstadoPago.Registrado)
        {
            throw new ExcepcionDeDominio(
                "Solo un pago en estado Registrado puede confirmarse.",
                "PAGO_ESTADO_INVALIDO");
        }

        if (actorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El usuario que confirma el pago es obligatorio.", "USUARIO_PAGO_INVALIDO");
        }

        Estado = EstadoPago.Confirmado;
        ConfirmadoPorUsuarioId = actorUsuarioId;
        ConfirmadoPorNombre = string.IsNullOrWhiteSpace(actorNombre)
            ? actorUsuarioId.ToString("D")
            : actorNombre.Trim();
        ConfirmadoEnUtc = ahoraUtc;
    }

    internal void MarcarIncidencia(
        TipoIncidenciaPago tipo,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc)
    {
        if (Estado is EstadoPago.Fallido or EstadoPago.Devuelto)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.DesembolsoYaMarcadoIncidencia,
                "DESEMBOLSO_YA_MARCADO_INCIDENCIA");
        }

        if (Estado != EstadoPago.Confirmado)
        {
            throw new ExcepcionDeDominio(
                "Solo un pago confirmado puede marcarse como fallido o devuelto.",
                "PAGO_NO_CONFIRMADO");
        }

        if (actorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El usuario que registra la incidencia es obligatorio.", "USUARIO_PAGO_INVALIDO");
        }

        Estado = tipo == TipoIncidenciaPago.Fallido ? EstadoPago.Fallido : EstadoPago.Devuelto;
        TipoIncidencia = tipo;
        IncidenciaRegistradaPorUsuarioId = actorUsuarioId;
        IncidenciaRegistradaPorNombre = string.IsNullOrWhiteSpace(actorNombre)
            ? actorUsuarioId.ToString("D")
            : actorNombre.Trim();
        IncidenciaRegistradaEnUtc = ahoraUtc;
    }
}
