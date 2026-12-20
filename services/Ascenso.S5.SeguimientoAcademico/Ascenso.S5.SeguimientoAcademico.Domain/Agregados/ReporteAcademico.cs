using Ascenso.S5.SeguimientoAcademico.Domain.Eventos;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

/// <summary>
/// Agregado ReporteAcademico (DDD_v3.3 §12, lámina 44): rendimiento académico de una beca en un periodo.
/// Es append-only: no expone ningún método que lo modifique, conserva su autor y su fecha de entrega
/// (HU-24.2 Escenario 5) y calcula al registrarse si llegó tarde frente al <see cref="PlazoReporte"/> (HU-24.1).
/// Solo guarda IDs de otros agregados (<see cref="BecaId"/>, <see cref="UniversidadOrigenId"/>).
/// </summary>
public sealed class ReporteAcademico : RaizDeAgregado<Guid>
{
    public const int LongitudMaximaEstadoMatricula = 200;

    public Guid BecaId { get; private set; }
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public Promedio Promedio { get; private set; } = null!;
    public int MateriasAprobadas { get; private set; }
    public int MateriasReprobadas { get; private set; }
    public EstadoMatriculaClasificado Matricula { get; private set; } = null!;
    public OrigenReporte Origen { get; private set; }

    /// <summary>Universidad que registró el reporte, a mano (HU-24.2) o por API (HU-24.3); nula si lo entregó el becario.</summary>
    public Guid? UniversidadOrigenId { get; private set; }

    public Guid AutorId { get; private set; }
    public DateTimeOffset EntregadoUtc { get; private set; }
    public bool Tardio { get; private set; }

    private ReporteAcademico()
    {
    }

    private ReporteAcademico(
        Guid id,
        Guid becaId,
        CodigoPeriodo periodo,
        Promedio promedio,
        int materiasAprobadas,
        int materiasReprobadas,
        EstadoMatriculaClasificado matricula,
        OrigenReporte origen,
        Guid? universidadOrigenId,
        Guid autorId,
        DateTimeOffset entregadoUtc,
        bool tardio)
        : base(id)
    {
        BecaId = becaId;
        Periodo = periodo;
        Promedio = promedio;
        MateriasAprobadas = materiasAprobadas;
        MateriasReprobadas = materiasReprobadas;
        Matricula = matricula;
        Origen = origen;
        UniversidadOrigenId = universidadOrigenId;
        AutorId = autorId;
        EntregadoUtc = entregadoUtc;
        Tardio = tardio;
    }

    /// <summary>
    /// Registra el reporte (HU-24.1, HU-24.2). Exige los cuatro datos; si falta alguno lanza el mensaje literal
    /// de HU-24.1 FA-1. Sin plazo registrado el reporte no se marca tardío (design.md §8, decisión provisional).
    /// </summary>
    public static ReporteAcademico Registrar(
        Guid id,
        Guid becaId,
        CodigoPeriodo periodo,
        decimal? promedio,
        int? materiasAprobadas,
        int? materiasReprobadas,
        string? estadoMatricula,
        OrigenReporte origen,
        Guid? universidadOrigenId,
        Guid autorId,
        PlazoReporte? plazo,
        DateTimeOffset ahoraUtc,
        ClasificadorEstadoMatricula clasificador)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(clasificador);

        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del reporte es obligatorio.", "REPORTE_ID_INVALIDO");
        }

        if (becaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la beca es obligatorio.", "BECA_ID_INVALIDO");
        }

        if (autorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El autor del reporte es obligatorio.", "AUTOR_OBLIGATORIO");
        }

        if (promedio is null || materiasAprobadas is null || materiasReprobadas is null
            || string.IsNullOrWhiteSpace(estadoMatricula))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.DatosIncompletos, "REPORTE_DATOS_INCOMPLETOS");
        }

        if (estadoMatricula.Length > LongitudMaximaEstadoMatricula)
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.EstadoMatriculaDemasiadoLargo, "ESTADO_MATRICULA_INVALIDO");
        }

        if (materiasAprobadas < 0 || materiasReprobadas < 0)
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.MateriasNegativas, "MATERIAS_NEGATIVAS");
        }

        if (origen != OrigenReporte.BECARIO && (universidadOrigenId is null || universidadOrigenId == Guid.Empty))
        {
            throw new ExcepcionDeDominio(
                "El reporte registrado por la universidad debe indicar la universidad de origen.",
                "UNIVERSIDAD_ORIGEN_OBLIGATORIA");
        }

        if (origen == OrigenReporte.BECARIO)
        {
            universidadOrigenId = null;
        }

        if (plazo is not null && plazo.Periodo != periodo)
        {
            throw new ExcepcionDeDominio(
                "La fecha límite no corresponde al periodo del reporte.",
                "PLAZO_PERIODO_DISTINTO");
        }

        var tardio = plazo?.Vencido(ahoraUtc) ?? false;

        var reporte = new ReporteAcademico(
            id,
            becaId,
            periodo,
            new Promedio(promedio.Value),
            materiasAprobadas.Value,
            materiasReprobadas.Value,
            clasificador.Clasificar(estadoMatricula, universidadOrigenId),
            origen,
            universidadOrigenId,
            autorId,
            ahoraUtc,
            tardio);

        reporte.Registrar(new ReporteAcademicoRegistrado(reporte.Id, becaId, periodo.Valor, origen, tardio, ahoraUtc));
        return reporte;
    }

    /// <summary>Indica si el reporte se entregó después de la fecha límite (DDD_v3.3 §12).</summary>
    public bool EsTardio() => Tardio;
}
