using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;

/// <summary>
/// Entidad hija del agregado <see cref="Consulta"/> que almacena un mensaje en texto plano literal (anti-XSS).
/// </summary>
public sealed class MensajeConsulta : Entidad<Guid>
{
    public Guid ConsultaId { get; private set; }
    public Guid AutorUsuarioId { get; private set; }
    public string AutorRol { get; private set; } = string.Empty;
    public string Texto { get; private set; } = string.Empty;
    public DateTimeOffset EnviadoEnUtc { get; private set; }

    private MensajeConsulta()
    {
    }

    internal MensajeConsulta(
        Guid id,
        Guid consultaId,
        Guid autorUsuarioId,
        string autorRol,
        string texto,
        DateTimeOffset enviadoEnUtc) : base(id)
    {
        ConsultaId = consultaId;
        AutorUsuarioId = autorUsuarioId;
        AutorRol = string.IsNullOrWhiteSpace(autorRol) ? "USUARIO" : autorRol.Trim();
        // Se conserva literalmente como texto plano (sin interpretar ni ejecutar etiquetas HTML/scripts).
        Texto = texto;
        EnviadoEnUtc = enviadoEnUtc;
    }
}
