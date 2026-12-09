using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Sección académica del perfil vivo del postulante, tolerante a guardado parcial (HU-01.1, DDD §9b).
/// </summary>
public sealed record PerfilAcademico
{
    public string? Carrera { get; private set; }
    public CodigoPeriodo? PeriodoActual { get; private set; }

    public bool EstaCompleto =>
        !string.IsNullOrWhiteSpace(Carrera) &&
        PeriodoActual is not null;

    public static PerfilAcademico Vacio => new(null, null);

    private PerfilAcademico()
    {
    }

    public PerfilAcademico(string? carrera, CodigoPeriodo? periodoActual)
    {
        var carreraLimpia = string.IsNullOrWhiteSpace(carrera) ? null : carrera.Trim();
        if (carreraLimpia is not null && carreraLimpia.Length > 150)
        {
            throw new ExcepcionDeDominio(
                "El nombre de la carrera no puede superar los 150 caracteres.",
                "CARRERA_INVALIDA");
        }

        Carrera = carreraLimpia;
        PeriodoActual = periodoActual;
    }
}
