using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

/// <summary>Catálogo cerrado interno del estado de matrícula (ADR-29, C10).</summary>
public enum EstadoMatricula
{
    INSCRITO = 1,
    RETIRADO = 2,
    CONGELADO = 3,
    EGRESADO = 4,
    NO_RECONOCIDO = 5
}

/// <summary>
/// Estado de matrícula recibido (texto libre) y su clasificación interna (ADR-29, R37/A7).
/// Siempre conserva el texto original exacto para auditoría.
/// </summary>
public sealed record EstadoMatriculaClasificado
{
    public string TextoOriginal { get; }
    public EstadoMatricula Clasificacion { get; }

    public EstadoMatriculaClasificado(string textoOriginal, EstadoMatricula clasificacion)
    {
        if (string.IsNullOrWhiteSpace(textoOriginal))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.DatosIncompletos, "REPORTE_DATOS_INCOMPLETOS");
        }

        TextoOriginal = textoOriginal;
        Clasificacion = clasificacion;
    }
}

/// <summary>Origen del reporte académico (DDD_v3.3 §12; HU-24.1, HU-24.2, HU-24.3).</summary>
public enum OrigenReporte
{
    BECARIO = 1,
    ENLACE_UNIVERSIDAD = 2,
    API_UNIVERSIDAD = 3
}
