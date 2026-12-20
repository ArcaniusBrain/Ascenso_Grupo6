using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;

/// <summary>Estado del envío de una universidad (contracts/openapi.yaml, ResultadoLote).</summary>
public enum EstadoLote
{
    ACEPTADO = 1,
    EN_PROCESO = 2,
    PROCESADO = 3
}

public enum ResultadoFila
{
    PENDIENTE = 1,
    REGISTRADO = 2,
    RECHAZADO = 3
}

/// <summary>Reporte tal como lo envió la universidad; los datos pueden faltar (HU-24.3 FA-3).</summary>
public sealed record DatosFilaLote(
    string? CodigoEstudiante,
    decimal? Promedio,
    int? MateriasAprobadas,
    int? MateriasReprobadas,
    string? EstadoMatricula);

/// <summary>
/// Recepción duradera de un envío de reportes por API (HU-24.3, N7). Es un registro técnico, no un agregado del DDD:
/// las reglas del reporte siguen en <see cref="ReporteAcademico"/>. La clave es (universidad, lote), así que una
/// universidad nunca ve ni pisa el lote de otra.
/// </summary>
public sealed class LoteReportes
{
    private readonly List<FilaLoteReportes> _filas = [];

    public Guid UniversidadId { get; private set; }
    public Guid LoteId { get; private set; }
    public string CodigoPeriodo { get; private set; } = string.Empty;

    /// <summary>Cuenta de servicio de la universidad que envió el lote: es la autora de sus reportes.</summary>
    public Guid EmisorId { get; private set; }

    /// <summary>Momento del envío. Decide la entrega tardía, aunque el proceso termine después.</summary>
    public DateTimeOffset RecibidoUtc { get; private set; }

    public string Huella { get; private set; } = string.Empty;
    public int Recibidos { get; private set; }
    public EstadoLote Estado { get; private set; }

    public IReadOnlyCollection<FilaLoteReportes> Filas => _filas.AsReadOnly();

    private LoteReportes()
    {
    }

    public static LoteReportes Recibir(
        Guid universidadId,
        Guid loteId,
        Guid emisorId,
        CodigoPeriodo periodo,
        IReadOnlyList<DatosFilaLote> reportes,
        DateTimeOffset recibidoUtc)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(reportes);

        if (universidadId == Guid.Empty || loteId == Guid.Empty || emisorId == Guid.Empty || reportes.Count == 0)
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.LoteInvalido, "LOTE_INVALIDO");
        }

        var lote = new LoteReportes
        {
            UniversidadId = universidadId,
            LoteId = loteId,
            EmisorId = emisorId,
            CodigoPeriodo = periodo.Valor,
            RecibidoUtc = recibidoUtc,
            Huella = CalcularHuella(periodo, reportes),
            Recibidos = reportes.Count,
            Estado = EstadoLote.ACEPTADO
        };

        for (var i = 0; i < reportes.Count; i++)
        {
            lote._filas.Add(new FilaLoteReportes(universidadId, loteId, i + 1, reportes[i]));
        }

        return lote;
    }

    /// <summary>Un reenvío solo es el mismo envío si el contenido coincide (HU-24.3 E7).</summary>
    public bool EsElMismoEnvio(CodigoPeriodo periodo, IReadOnlyList<DatosFilaLote> reportes) =>
        string.Equals(Huella, CalcularHuella(periodo, reportes), StringComparison.Ordinal);

    public void IniciarProceso()
    {
        if (Estado == EstadoLote.ACEPTADO)
        {
            Estado = EstadoLote.EN_PROCESO;
        }
    }

    public void Terminar() => Estado = EstadoLote.PROCESADO;

    private static string CalcularHuella(CodigoPeriodo periodo, IReadOnlyList<DatosFilaLote> reportes) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { periodo.Valor, reportes })));
}

/// <summary>Un reporte del envío y su resultado.</summary>
public sealed class FilaLoteReportes
{
    public Guid UniversidadId { get; private set; }
    public Guid LoteId { get; private set; }

    /// <summary>Posición en el envío, desde 1.</summary>
    public int Numero { get; private set; }

    public string? CodigoEstudiante { get; private set; }
    public decimal? Promedio { get; private set; }
    public int? MateriasAprobadas { get; private set; }
    public int? MateriasReprobadas { get; private set; }
    public string? EstadoMatricula { get; private set; }

    public ResultadoFila Resultado { get; private set; }
    public string? Motivo { get; private set; }
    public bool Tardio { get; private set; }
    public bool MatriculaReconocida { get; private set; } = true;

    /// <summary>Falso mientras falte registrar el reporte en alguna beca de la persona (C2).</summary>
    public bool Completada { get; private set; }

    private FilaLoteReportes()
    {
    }

    internal FilaLoteReportes(Guid universidadId, Guid loteId, int numero, DatosFilaLote datos)
    {
        UniversidadId = universidadId;
        LoteId = loteId;
        Numero = numero;
        CodigoEstudiante = datos.CodigoEstudiante;
        Promedio = datos.Promedio;
        MateriasAprobadas = datos.MateriasAprobadas;
        MateriasReprobadas = datos.MateriasReprobadas;
        EstadoMatricula = datos.EstadoMatricula;
        Resultado = ResultadoFila.PENDIENTE;
    }

    /// <summary>Anota un reporte registrado. <paramref name="esElUltimo"/> cierra la fila.</summary>
    public void AnotarRegistro(ReporteAcademico reporte, bool esElUltimo)
    {
        ArgumentNullException.ThrowIfNull(reporte);
        ExigirAbierta();

        Resultado = ResultadoFila.REGISTRADO;
        Tardio |= reporte.Tardio;
        MatriculaReconocida = reporte.Matricula.Clasificacion != Agregados.EstadoMatricula.NO_RECONOCIDO;
        Completada = esElUltimo;
    }

    /// <summary>
    /// Cierra la fila sin reportes nuevos. Si el proceso se había interrumpido después de registrar alguno, la fila
    /// conserva su resultado.
    /// </summary>
    public void CerrarSinNuevos(string motivo)
    {
        ExigirAbierta();

        if (Resultado == ResultadoFila.PENDIENTE)
        {
            Resultado = ResultadoFila.RECHAZADO;
            Motivo = motivo;
        }

        Completada = true;
    }

    private void ExigirAbierta()
    {
        if (Completada)
        {
            throw new ExcepcionDeDominio("El reporte del envío ya tiene un resultado.", "FILA_YA_RESUELTA");
        }
    }
}
