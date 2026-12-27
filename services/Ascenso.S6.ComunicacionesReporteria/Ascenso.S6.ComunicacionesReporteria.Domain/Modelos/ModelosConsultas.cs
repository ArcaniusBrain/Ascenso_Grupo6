using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

/// <summary>Estados del ciclo de vida de una consulta en S6 (RF-32 · HU-32.1, HU-32.2).</summary>
public enum EstadoConsulta
{
    ABIERTA = 1,
    RESPONDIDA = 2,
    CERRADA = 3
}

/// <summary>Tipo de sujeto opcional al que puede asociarse una consulta (R44, R30).</summary>
public enum TipoSujetoConsulta
{
    POSTULACION = 1,
    BECA = 2
}

/// <summary>
/// Objeto de valor que representa la referencia opcional de una consulta a una postulación o beca propia (R44).
/// </summary>
public sealed record SujetoOpcional
{
    public TipoSujetoConsulta Tipo { get; }
    public Guid ReferenciaId { get; }

    private SujetoOpcional()
    {
    }

    public SujetoOpcional(TipoSujetoConsulta tipo, Guid referenciaId)
    {
        if (!Enum.IsDefined(tipo))
        {
            throw new ExcepcionDeDominio("El tipo de sujeto de la consulta no es válido.", "SUJETO_CONSULTA_INVALIDO");
        }

        if (referenciaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica una referencia válida para asociar la consulta.", "SUJETO_CONSULTA_INVALIDO");
        }

        Tipo = tipo;
        ReferenciaId = referenciaId;
    }

    public static SujetoOpcional Crear(TipoSujetoConsulta tipo, Guid referenciaId) => new(tipo, referenciaId);
}
