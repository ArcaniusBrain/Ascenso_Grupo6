using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

/// <summary>Qué se cuenta: personas distintas (por <c>PostulanteId</c>, 1:1 con la cédula) o registros.</summary>
public enum UnidadConteo
{
    Personas = 1,
    Registros = 2
}

/// <summary>
/// Definiciones del consolidado que el Anexo B de HU-34.1 deja abiertas (#1, #2 y #5), concentradas en un solo
/// lugar (design D5). <see cref="Provisional"/> usa los valores de los escenarios de la HU, aceptados
/// provisionalmente por el usuario el 17-dic-2026. Una beca Inactiva, Revocada o Concluida nunca cuenta como
/// becario activo, cualquiera sea la definición (C3, HU-34.1).
/// </summary>
public sealed class PoliticaConteoConsolidado
{
    private static readonly EstadoBecaProyectado[] EstadosQueNuncaCuentan =
    [
        EstadoBecaProyectado.Inactiva,
        EstadoBecaProyectado.Revocada,
        EstadoBecaProyectado.Concluida
    ];

    public PoliticaConteoConsolidado(
        IEnumerable<EstadoBecaProyectado> estadosQueCuentanComoActivo,
        UnidadConteo contarBecariosPor,
        UnidadConteo contarPostulantesPor)
    {
        var estados = estadosQueCuentanComoActivo.ToHashSet();
        if (estados.Count == 0)
        {
            throw new ExcepcionDeDominio(
                "La política debe indicar al menos un estado que cuente como becario activo.",
                "POLITICA_CONTEO_INVALIDA");
        }

        if (estados.Overlaps(EstadosQueNuncaCuentan))
        {
            throw new ExcepcionDeDominio(
                "Una beca Inactiva, Revocada o Concluida no cuenta como becario activo.",
                "POLITICA_CONTEO_INVALIDA");
        }

        EstadosQueCuentanComoActivo = estados;
        ContarBecariosPor = contarBecariosPor;
        ContarPostulantesPor = contarPostulantesPor;
    }

    /// <summary>
    /// Valores provisionales (Anexo B HU-34.1 #1, #2 y #5): solo Activa, y personas distintas para becarios y
    /// postulantes.
    /// </summary>
    public static PoliticaConteoConsolidado Provisional { get; } = new(
        [EstadoBecaProyectado.Activa],
        UnidadConteo.Personas,
        UnidadConteo.Personas);

    public IReadOnlySet<EstadoBecaProyectado> EstadosQueCuentanComoActivo { get; }

    public UnidadConteo ContarBecariosPor { get; }

    public UnidadConteo ContarPostulantesPor { get; }

    public bool CuentaComoActivo(EstadoBecaProyectado? estado) =>
        estado is not null
        && !EstadosQueNuncaCuentan.Contains(estado.Value)
        && EstadosQueCuentanComoActivo.Contains(estado.Value);
}
