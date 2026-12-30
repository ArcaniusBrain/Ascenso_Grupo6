using Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Agregado raíz CicloPostulacion (DDD v3.3 §9a, RF-02, HU-02.1, HU-02.2).
/// Define la ventana común en UTC-4 (sin fechas propias por universidad), el cupo de becarios nuevos
/// independiente del cupo total del programa, los criterios de elegibilidad adicionales y los documentos requeridos.
/// </summary>
public sealed class CicloPostulacion : RaizDeAgregado<Guid>
{
    private readonly List<CriterioElegibilidad> _criterios = [];
    private readonly List<DocumentoRequerido> _documentos = [];

    public RubricaAplicada? RubricaAplicada { get; private set; }
    public DateOnly? CierreRevision { get; private set; }
    public Guid? AbiertoPor { get; private set; }
    public DateTimeOffset? EvaluacionAbiertaUtc { get; private set; }

    public void AbrirEvaluacion(RubricaAplicada rubrica, DateOnly cierre, Guid actor, DateTimeOffset ahora, int version)
    {
        if (RubricaAplicada != null || Version != version)
            throw new ExcepcionDeDominio("La evaluación de este ciclo ya comenzó o el ciclo cambió.", "EVALUACION_CONFLICTO");
        if (actor == Guid.Empty || rubrica.CicloId != Id || cierre < DateOnly.FromDateTime(ahora.ToOffset(TimeSpan.FromHours(-4)).DateTime))
            throw new ExcepcionDeDominio("Revisa el ciclo y el cierre de revisión.", "PERIODO_INVALIDO");
        RubricaAplicada = rubrica;
        CierreRevision = cierre;
        AbiertoPor = actor;
        EvaluacionAbiertaUtc = ahora;
        IncrementarVersion();
    }

    public Guid ProgramaId { get; private set; }
    public CodigoPeriodo CodigoPeriodo { get; private set; } = null!;
    public DateOnly FechaApertura { get; private set; }
    public DateOnly FechaCierre { get; private set; }
    public int CupoNuevos { get; private set; }
    public bool Publicado { get; private set; }
    public DateTimeOffset? FechaPublicacionUtc { get; private set; }

    public IReadOnlyCollection<CriterioElegibilidad> Criterios => _criterios.AsReadOnly();
    public IReadOnlyCollection<DocumentoRequerido> Documentos => _documentos.AsReadOnly();

    private CicloPostulacion()
    {
    }

    private CicloPostulacion(
        Guid id,
        Guid programaId,
        CodigoPeriodo codigoPeriodo,
        DateOnly fechaApertura,
        DateOnly fechaCierre,
        int cupoNuevos,
        IEnumerable<CriterioElegibilidad>? criterios,
        IEnumerable<DocumentoRequerido>? documentos)
        : base(id)
    {
        ProgramaId = programaId;
        CodigoPeriodo = codigoPeriodo;
        FechaApertura = fechaApertura;
        FechaCierre = fechaCierre;
        CupoNuevos = cupoNuevos;
        Publicado = false;
        FechaPublicacionUtc = null;

        if (criterios is not null)
        {
            _criterios.AddRange(criterios);
        }

        if (documentos is not null)
        {
            _documentos.AddRange(documentos);
        }
    }

    public static CicloPostulacion Crear(
        Guid programaId,
        CodigoPeriodo codigoPeriodo,
        DateOnly fechaApertura,
        DateOnly fechaCierre,
        int? cupoNuevos,
        IEnumerable<CriterioElegibilidad>? criterios = null,
        IEnumerable<DocumentoRequerido>? documentos = null,
        Guid? id = null)
    {
        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del programa es obligatorio.",
                "CICLO_PROGRAMA_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(codigoPeriodo);

        ValidarFechas(fechaApertura, fechaCierre);
        var cupoValidado = ValidarCupo(cupoNuevos);

        var cicloId = id is { } especificado && especificado != Guid.Empty
            ? especificado
            : Guid.NewGuid();

        return new CicloPostulacion(
            cicloId,
            programaId,
            codigoPeriodo,
            fechaApertura,
            fechaCierre,
            cupoValidado,
            criterios,
            documentos);
    }

    public void ActualizarConfiguracion(
        DateOnly fechaApertura,
        DateOnly fechaCierre,
        int? cupoNuevos,
        IEnumerable<CriterioElegibilidad>? criterios = null,
        IEnumerable<DocumentoRequerido>? documentos = null)
    {
        ExigirNoPublicado();
        ValidarFechas(fechaApertura, fechaCierre);
        var cupoValidado = ValidarCupo(cupoNuevos);

        FechaApertura = fechaApertura;
        FechaCierre = fechaCierre;
        CupoNuevos = cupoValidado;

        if (criterios is not null)
        {
            _criterios.Clear();
            _criterios.AddRange(criterios);
        }

        if (documentos is not null)
        {
            _documentos.Clear();
            _documentos.AddRange(documentos);
        }

        IncrementarVersion();
    }

    public void ConfigurarCriterios(IEnumerable<CriterioElegibilidad>? criterios)
    {
        ExigirNoPublicado();

        _criterios.Clear();
        if (criterios is not null)
        {
            _criterios.AddRange(criterios);
        }

        IncrementarVersion();
    }

    public void ConfigurarDocumentos(IEnumerable<DocumentoRequerido>? documentos)
    {
        ExigirNoPublicado();

        _documentos.Clear();
        if (documentos is not null)
        {
            _documentos.AddRange(documentos);
        }

        IncrementarVersion();
    }

    public void Publicar(DateTimeOffset fechaPublicacionUtc)
    {
        if (Publicado)
        {
            throw new ExcepcionDeDominio(
                "El ciclo de postulación ya se encuentra publicado.",
                "CICLO_YA_PUBLICADO");
        }

        Publicado = true;
        FechaPublicacionUtc = fechaPublicacionUtc;
        IncrementarVersion();

        Registrar(new CicloPublicadoDominio(
            Id,
            ProgramaId,
            CodigoPeriodo.Valor,
            CupoNuevos,
            FechaApertura,
            FechaCierre,
            fechaPublicacionUtc));
    }

    private void ExigirNoPublicado()
    {
        if (Publicado)
        {
            throw new ExcepcionDeDominio(
                "No se puede modificar un ciclo que ya fue publicado.",
                "CICLO_YA_PUBLICADO");
        }
    }

    private static void ValidarFechas(DateOnly fechaApertura, DateOnly fechaCierre)
    {
        if (fechaCierre <= fechaApertura)
        {
            throw new ExcepcionDeDominio(
                "La fecha de cierre debe ser posterior a la fecha de apertura.",
                "CICLO_FECHAS_INVALIDAS");
        }
    }

    private static int ValidarCupo(int? cupoNuevos)
    {
        if (!cupoNuevos.HasValue || cupoNuevos.Value <= 0)
        {
            throw new ExcepcionDeDominio(
                "Indica el cupo disponible del ciclo.",
                "CICLO_CUPO_INVALIDO");
        }

        return cupoNuevos.Value;
    }
}
