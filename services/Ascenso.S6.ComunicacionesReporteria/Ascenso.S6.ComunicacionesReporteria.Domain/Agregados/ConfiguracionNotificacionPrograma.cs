using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;

/// <summary>
/// Raíz de agregado de configuración de canales y recordatorios por programa en S6
/// (RF-29 · HU-29.1, RF-30 · HU-30.1, ADR-25).
/// El correo electrónico es siempre el canal mínimo e irremovible.
/// </summary>
public sealed class ConfiguracionNotificacionPrograma : RaizDeAgregado<Guid>
{
    public const string CodigoCorreoCanalMinimo = "CORREO_CANAL_MINIMO";
    public const string MensajeCorreoCanalMinimo = "El correo electrónico es el canal mínimo y no se puede desactivar.";

    public const string CodigoAnticipacionInvalida = "ANTICIPACION_RECORDATORIO_INVALIDA";
    public const string MensajeAnticipacionInvalida = "Indica cuántos días antes del vencimiento se envía el recordatorio.";

    private List<CanalNotificacionTipo> _canalesAdicionales = [];
    private List<int> _diasAnticipacionRecordatorio = [];

    public Guid ProgramaId { get; private set; }
    public IReadOnlyCollection<CanalNotificacionTipo> CanalesAdicionales => _canalesAdicionales.AsReadOnly();
    public IReadOnlyList<int> DiasAnticipacionRecordatorio => _diasAnticipacionRecordatorio.AsReadOnly();
    public DateTimeOffset ActualizadoEnUtc { get; private set; }

    private ConfiguracionNotificacionPrograma()
    {
    }

    private ConfiguracionNotificacionPrograma(
        Guid id,
        Guid programaId,
        DateTimeOffset actualizadoEnUtc) : base(id)
    {
        ProgramaId = programaId;
        ActualizadoEnUtc = actualizadoEnUtc;
    }

    public static ConfiguracionNotificacionPrograma CrearPorDefecto(
        Guid programaId,
        DateTimeOffset ahoraUtc)
    {
        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el programa para la configuración de notificaciones.", "PROGRAMA_INVALIDO");
        }

        return new ConfiguracionNotificacionPrograma(Guid.NewGuid(), programaId, ahoraUtc);
    }

    public IReadOnlyList<CanalNotificacionTipo> ObtenerCanalesActivos()
    {
        var activos = new List<CanalNotificacionTipo>(_canalesAdicionales.Count + 1)
        {
            CanalNotificacionTipo.Correo
        };
        activos.AddRange(_canalesAdicionales);
        return activos;
    }

    public bool TieneCanalActivo(CanalNotificacionTipo canal) =>
        canal == CanalNotificacionTipo.Correo || _canalesAdicionales.Contains(canal);

    public void ActualizarCanales(
        bool incluirCorreo,
        IEnumerable<CanalNotificacionTipo>? canalesAdicionales,
        DateTimeOffset ahoraUtc)
    {
        if (!incluirCorreo)
        {
            throw new ExcepcionDeDominio(MensajeCorreoCanalMinimo, CodigoCorreoCanalMinimo);
        }

        var nuevosAdicionales = new List<CanalNotificacionTipo>();
        if (canalesAdicionales is not null)
        {
            foreach (var canal in canalesAdicionales)
            {
                if (!Enum.IsDefined(canal))
                {
                    throw new ExcepcionDeDominio("El canal de notificación indicado no es válido.", "CANAL_INVALIDO");
                }

                if (canal != CanalNotificacionTipo.Correo && !nuevosAdicionales.Contains(canal))
                {
                    nuevosAdicionales.Add(canal);
                }
            }
        }

        nuevosAdicionales.Sort();

        _canalesAdicionales.Clear();
        _canalesAdicionales.AddRange(nuevosAdicionales);
        ActualizadoEnUtc = ahoraUtc;
        IncrementarVersion();
    }

    public void ActivarCanalAdicional(CanalNotificacionTipo canal, DateTimeOffset ahoraUtc)
    {
        if (!Enum.IsDefined(canal))
        {
            throw new ExcepcionDeDominio("El canal de notificación indicado no es válido.", "CANAL_INVALIDO");
        }

        if (canal == CanalNotificacionTipo.Correo || _canalesAdicionales.Contains(canal))
        {
            return;
        }

        _canalesAdicionales.Add(canal);
        _canalesAdicionales.Sort();
        ActualizadoEnUtc = ahoraUtc;
        IncrementarVersion();
    }

    public void DesactivarCanal(CanalNotificacionTipo canal, DateTimeOffset ahoraUtc)
    {
        if (canal == CanalNotificacionTipo.Correo)
        {
            throw new ExcepcionDeDominio(MensajeCorreoCanalMinimo, CodigoCorreoCanalMinimo);
        }

        if (_canalesAdicionales.Remove(canal))
        {
            ActualizadoEnUtc = ahoraUtc;
            IncrementarVersion();
        }
    }

    public void ActualizarDiasAnticipacion(IEnumerable<int>? dias, DateTimeOffset ahoraUtc)
    {
        var lista = dias?.ToList() ?? [];
        if (lista.Count == 0 || lista.Any(d => d <= 0))
        {
            throw new ExcepcionDeDominio(MensajeAnticipacionInvalida, CodigoAnticipacionInvalida);
        }

        var normalizados = lista
            .Distinct()
            .OrderByDescending(d => d)
            .ToList();

        _diasAnticipacionRecordatorio.Clear();
        _diasAnticipacionRecordatorio.AddRange(normalizados);
        ActualizadoEnUtc = ahoraUtc;
        IncrementarVersion();
    }
}
