using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Application.Puertos;

/// <summary>
/// Sistema académico de una universidad, resuelto desde un token de Keycloak ya verificado (HU-24.3; design.md §1).
/// No se construye con las cabeceras X-Actor-*.
/// </summary>
public sealed record EmisorUniversidad(Guid EmisorId, Guid UniversidadId)
{
    /// <summary>Rol con el que firma sus reportes en el registro de decisiones.</summary>
    public const string Rol = "API_UNIVERSIDAD";
}

/// <summary>Límite técnico provisional de reportes por envío (design.md, Risks).</summary>
public sealed record OpcionesLotes(int MaximoFilas = OpcionesLotes.MaximoFilasPorDefecto)
{
    public const int MaximoFilasPorDefecto = 1000;
}

/// <summary>Recepción duradera de los envíos por API. Los cambios se confirman con la unidad de trabajo.</summary>
public interface IAlmacenLotes
{
    Task<LoteReportes?> ObtenerAsync(Guid universidadId, Guid loteId, CancellationToken ct = default);

    Task AgregarAsync(LoteReportes lote, CancellationToken ct = default);

    Task<IReadOnlyList<int>> ListarPendientesAsync(Guid universidadId, Guid loteId, int maximo, CancellationToken ct = default);

    Task<FilaLoteReportes?> ObtenerFilaAsync(Guid universidadId, Guid loteId, int numero, CancellationToken ct = default);

    /// <summary>Filas ya resueltas, en el orden del envío.</summary>
    Task<IReadOnlyList<FilaLoteReportes>> ListarResueltasAsync(Guid universidadId, Guid loteId, CancellationToken ct = default);
}

/// <summary>
/// Correspondencia entre el código de estudiante y la persona becaria (ACL de S5, R40, DDD-23). No es un agregado.
/// </summary>
public interface ICodigosEstudiante
{
    Task<Guid?> ObtenerPersonaAsync(Guid universidadId, string codigoNormalizado, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, string>> ListarPorUniversidadAsync(Guid universidadId, CancellationToken ct = default);

    Task AsignarAsync(
        Guid universidadId,
        Guid postulanteId,
        CodigoEstudiante codigo,
        Guid asignadoPor,
        DateTimeOffset asignadoUtc,
        CancellationToken ct = default);
}

/// <summary>El mismo identificador de envío ya existe, con otro contenido o guardado por una solicitud simultánea.</summary>
public sealed class ExcepcionLoteDuplicado()
    : ExcepcionDeDominio(MensajesSeguimiento.LoteReutilizado, "LOTE_REUTILIZADO");

/// <summary>Otro proceso registró por API el reporte de la misma beca y periodo (índice único).</summary>
public sealed class ExcepcionReporteApiDuplicado()
    : ExcepcionDeDominio(MensajesSeguimiento.ReporteApiYaRegistrado, "REPORTE_API_YA_REGISTRADO");

/// <summary>El código ya identifica a otra persona de la universidad.</summary>
public sealed class ExcepcionCodigoEnUso()
    : ExcepcionDeDominio(MensajesSeguimiento.CodigoEstudianteEnUso, "CODIGO_ESTUDIANTE_EN_USO");
