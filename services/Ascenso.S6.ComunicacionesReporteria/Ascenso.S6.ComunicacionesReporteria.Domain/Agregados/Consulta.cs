using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;

/// <summary>
/// Raíz de agregado de mensajería de consultas entre postulantes/becarios y coordinadores de programa en S6
/// (RF-32 · HU-32.1, HU-32.2, R30, R44, ADR-16, ADR-25).
/// </summary>
public sealed class Consulta : RaizDeAgregado<Guid>
{
    public const string CodigoAsuntoVacio = "CONSULTA_ASUNTO_VACIO";
    public const string CodigoMensajeVacio = "CONSULTA_MENSAJE_VACIO";
    public const string MensajeConsultaVacia = "Escribe el mensaje de tu consulta antes de enviarla.";

    public const string CodigoRespuestaVacia = "RESPUESTA_VACIA";
    public const string MensajeRespuestaVacia = "Escribe una respuesta antes de enviarla.";

    public const string CodigoConsultaCerrada = "CONSULTA_CERRADA";
    public const string CodigoConsultaNoEncontrada = "CONSULTA_NO_ENCONTRADA";
    public const string CodigoConcurrenciaConflicto = "CONCURRENCIA_CONFLICTO";

    private readonly List<MensajeConsulta> _mensajes = [];

    public Guid AutorUsuarioId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public string Asunto { get; private set; } = string.Empty;
    public EstadoConsulta Estado { get; private set; }
    public SujetoOpcional? Sujeto { get; private set; }
    public DateTimeOffset CreadaEnUtc { get; private set; }
    public DateTimeOffset ActualizadaEnUtc { get; private set; }
    public DateTimeOffset? CerradaEnUtc { get; private set; }
    public IReadOnlyCollection<MensajeConsulta> Mensajes => _mensajes.AsReadOnly();

    private Consulta()
    {
    }

    private Consulta(
        Guid id,
        Guid autorUsuarioId,
        Guid programaId,
        string asunto,
        SujetoOpcional? sujeto,
        DateTimeOffset ahoraUtc) : base(id)
    {
        AutorUsuarioId = autorUsuarioId;
        ProgramaId = programaId;
        Asunto = asunto;
        Estado = EstadoConsulta.ABIERTA;
        Sujeto = sujeto;
        CreadaEnUtc = ahoraUtc;
        ActualizadaEnUtc = ahoraUtc;
    }

    public static Consulta Crear(
        Guid autorUsuarioId,
        string autorRol,
        Guid programaId,
        string asunto,
        string mensajeInicial,
        SujetoOpcional? sujeto,
        DateTimeOffset ahoraUtc)
    {
        if (autorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el programa al que corresponde la consulta.", "PROGRAMA_INVALIDO");
        }

        if (string.IsNullOrWhiteSpace(asunto))
        {
            throw new ExcepcionDeDominio("Escribe un asunto para la consulta.", CodigoAsuntoVacio);
        }

        if (string.IsNullOrWhiteSpace(mensajeInicial))
        {
            throw new ExcepcionDeDominio(MensajeConsultaVacia, CodigoMensajeVacio);
        }

        var consulta = new Consulta(
            Guid.NewGuid(),
            autorUsuarioId,
            programaId,
            asunto.Trim(),
            sujeto,
            ahoraUtc);

        var primerMensaje = new MensajeConsulta(
            Guid.NewGuid(),
            consulta.Id,
            autorUsuarioId,
            autorRol,
            mensajeInicial,
            ahoraUtc);

        consulta._mensajes.Add(primerMensaje);
        consulta.IncrementarVersion();
        return consulta;
    }

    public MensajeConsulta Responder(
        Guid autorUsuarioId,
        string autorRol,
        string texto,
        DateTimeOffset ahoraUtc)
    {
        if (autorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        if (string.IsNullOrWhiteSpace(texto))
        {
            throw new ExcepcionDeDominio(MensajeRespuestaVacia, CodigoRespuestaVacia);
        }

        if (Estado == EstadoConsulta.CERRADA)
        {
            throw new ExcepcionDeDominio("No se puede responder una consulta cerrada.", CodigoConsultaCerrada);
        }

        var respuesta = new MensajeConsulta(
            Guid.NewGuid(),
            Id,
            autorUsuarioId,
            autorRol,
            texto,
            ahoraUtc);

        _mensajes.Add(respuesta);
        Estado = EstadoConsulta.RESPONDIDA;
        ActualizadaEnUtc = ahoraUtc;
        IncrementarVersion();

        return respuesta;
    }

    public void Cerrar(DateTimeOffset ahoraUtc)
    {
        if (Estado == EstadoConsulta.CERRADA)
        {
            throw new ExcepcionDeDominio("La consulta ya se encuentra cerrada.", CodigoConsultaCerrada);
        }

        Estado = EstadoConsulta.CERRADA;
        CerradaEnUtc = ahoraUtc;
        ActualizadaEnUtc = ahoraUtc;
        IncrementarVersion();
    }
}
