using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;

/// <summary>
/// Raíz de agregado RegistroEnvio (RF-29, RF-30, DDD v3.3 §6.1 / §14, ADR-25).
/// Garantiza trazabilidad del resultado de entrega e idempotencia por clave
/// (DestinatarioId, Hito, AnticipacionDias, SujetoId, Canal).
/// </summary>
public sealed class RegistroEnvio : RaizDeAgregado<Guid>
{
    public Guid ProgramaId { get; private set; }
    public Guid DestinatarioId { get; private set; }
    public string? DestinatarioDireccion { get; private set; }
    public string Hito { get; private set; } = string.Empty;
    public int AnticipacionDias { get; private set; }
    public Guid SujetoId { get; private set; }
    public CanalNotificacionTipo Canal { get; private set; }
    public Guid? LoteId { get; private set; }
    public string Asunto { get; private set; } = string.Empty;
    public string Cuerpo { get; private set; } = string.Empty;
    public EstadoEnvio Estado { get; private set; }
    public int Intentos { get; private set; }
    public string? DetalleError { get; private set; }
    public DateTimeOffset CreadoEnUtc { get; private set; }
    public DateTimeOffset ActualizadoEnUtc { get; private set; }
    public DateTimeOffset? EntregadoEnUtc { get; private set; }

    public ClaveIdempotenciaEnvio ClaveIdempotencia =>
        new(DestinatarioId, Hito, AnticipacionDias, SujetoId, Canal);

    private RegistroEnvio()
    {
    }

    private RegistroEnvio(
        Guid id,
        Guid programaId,
        Guid destinatarioId,
        string? destinatarioDireccion,
        string hito,
        int anticipacionDias,
        Guid sujetoId,
        CanalNotificacionTipo canal,
        Guid? loteId,
        string asunto,
        string cuerpo,
        DateTimeOffset creadoEnUtc) : base(id)
    {
        ProgramaId = programaId;
        DestinatarioId = destinatarioId;
        DestinatarioDireccion = destinatarioDireccion;
        Hito = hito;
        AnticipacionDias = anticipacionDias;
        SujetoId = sujetoId;
        Canal = canal;
        LoteId = loteId;
        Asunto = asunto;
        Cuerpo = cuerpo;
        Estado = EstadoEnvio.PENDIENTE;
        Intentos = 0;
        CreadoEnUtc = creadoEnUtc;
        ActualizadoEnUtc = creadoEnUtc;
    }

    public static RegistroEnvio CrearPendiente(
        Guid programaId,
        Guid destinatarioId,
        string? destinatarioDireccion,
        string hito,
        int anticipacionDias,
        Guid sujetoId,
        CanalNotificacionTipo canal,
        string asunto,
        string cuerpo,
        DateTimeOffset ahoraUtc,
        Guid? loteId = null)
    {
        if (destinatarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el destinatario de la notificación.", "DESTINATARIO_INVALIDO");
        }

        if (string.IsNullOrWhiteSpace(hito))
        {
            throw new ExcepcionDeDominio("Indica el hito de la notificación.", "HITO_INVALIDO");
        }

        if (anticipacionDias < 0)
        {
            throw new ExcepcionDeDominio("La anticipación en días no puede ser negativa.", "ANTICIPACION_INVALIDA");
        }

        if (sujetoId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica la entidad asociada al envío.", "SUJETO_INVALIDO");
        }

        if (!Enum.IsDefined(canal))
        {
            throw new ExcepcionDeDominio("El canal de notificación indicado no es válido.", "CANAL_INVALIDO");
        }

        if (string.IsNullOrWhiteSpace(asunto))
        {
            throw new ExcepcionDeDominio("Indica el asunto de la notificación.", "ASUNTO_INVALIDO");
        }

        if (string.IsNullOrWhiteSpace(cuerpo))
        {
            throw new ExcepcionDeDominio("Indica el cuerpo de la notificación.", "CUERPO_INVALIDO");
        }

        return new RegistroEnvio(
            Guid.NewGuid(),
            programaId,
            destinatarioId,
            string.IsNullOrWhiteSpace(destinatarioDireccion) ? null : destinatarioDireccion.Trim(),
            hito.Trim().ToUpperInvariant(),
            anticipacionDias,
            sujetoId,
            canal,
            loteId,
            asunto.Trim(),
            cuerpo.Trim(),
            ahoraUtc);
    }

    public Guid? VerificacionComiteId { get; private set; }
    public DateOnly? DiaValidado { get; private set; }

    public void SolicitarVigencia(Guid verificacion, DateTimeOffset ahora)
    {
        if (Estado != EstadoEnvio.PENDIENTE || verificacion == Guid.Empty)
            throw new ExcepcionDeDominio("Envío no pendiente.", "ENVIO_NO_PENDIENTE");
        Estado = EstadoEnvio.VALIDANDO;
        VerificacionComiteId = verificacion;
        DiaValidado = null;
        ActualizadoEnUtc = ahora;
        IncrementarVersion();
    }

    public void AutorizarIntento(Guid verificacion, DateOnly dia, DateTimeOffset ahora)
    {
        if (Estado != EstadoEnvio.VALIDANDO || VerificacionComiteId != verificacion)
            throw new ExcepcionDeDominio("Verificación no vigente.", "VERIFICACION_INVALIDA");
        Estado = EstadoEnvio.PENDIENTE;
        DiaValidado = dia;
        ActualizadoEnUtc = ahora;
        IncrementarVersion();
    }

    public void DescartarVerificacion(DateTimeOffset ahora)
    {
        if (Estado != EstadoEnvio.VALIDANDO) return;
        Estado = EstadoEnvio.PENDIENTE;
        VerificacionComiteId = null;
        DiaValidado = null;
        ActualizadoEnUtc = ahora;
        IncrementarVersion();
    }

    public void OmitirAviso(DateTimeOffset ahora)
    {
        if (Estado is not (EstadoEnvio.PENDIENTE or EstadoEnvio.VALIDANDO)) return;
        Estado = EstadoEnvio.OMITIDO;
        DetalleError = "El aviso ya no es aplicable.";
        ActualizadoEnUtc = ahora;
        IncrementarVersion();
    }

    public void ActualizarDestino(string? destino) => DestinatarioDireccion = destino?.Trim();

    public void MarcarEntregado(DateTimeOffset enUtc)
    {
        if (Estado == EstadoEnvio.ENTREGADO)
        {
            throw new ExcepcionDeDominio("El envío ya fue marcado como entregado.", "ENVIO_YA_ENTREGADO");
        }

        Estado = EstadoEnvio.ENTREGADO;
        Intentos = Intentos == 0 ? 1 : Intentos;
        DetalleError = null;
        EntregadoEnUtc = enUtc;
        ActualizadoEnUtc = enUtc;
        IncrementarVersion();
    }

    public void MarcarFallido(string detalleError, DateTimeOffset enUtc)
    {
        if (Estado == EstadoEnvio.ENTREGADO)
        {
            throw new ExcepcionDeDominio("Un envío entregado no puede marcarse como fallido.", "ENVIO_YA_ENTREGADO");
        }

        Estado = EstadoEnvio.FALLIDO;
        Intentos = Intentos == 0 ? 1 : Intentos;
        DetalleError = string.IsNullOrWhiteSpace(detalleError)
            ? "Error desconocido al entregar la notificación."
            : detalleError.Trim();
        ActualizadoEnUtc = enUtc;
        IncrementarVersion();
    }

    public void PrepararReintento(DateTimeOffset enUtc)
    {
        if (Estado != EstadoEnvio.FALLIDO)
        {
            throw new ExcepcionDeDominio("Solo se pueden reintentar envíos en estado FALLIDO.", "ENVIO_NO_REINTENTABLE");
        }

        Estado = EstadoEnvio.PENDIENTE;
        VerificacionComiteId = null;
        DiaValidado = null;
        Intentos++;
        ActualizadoEnUtc = enUtc;
        IncrementarVersion();
    }
}
