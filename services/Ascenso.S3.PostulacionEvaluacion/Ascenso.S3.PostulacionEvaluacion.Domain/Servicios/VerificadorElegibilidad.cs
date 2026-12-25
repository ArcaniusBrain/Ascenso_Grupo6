using System.Globalization;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;

/// <summary>
/// Restricciones de universidades y carreras vigentes del programa en S2 al momento de la postulación (C17).
/// </summary>
public sealed record RestriccionesProgramaS2(
    IReadOnlyCollection<Guid> UniversidadesElegibles,
    IReadOnlyCollection<string> CarrerasElegibles,
    bool UniversidadAliadaActiva = true)
{
    public static RestriccionesProgramaS2 SinRestricciones => new([], [], true);
}

/// <summary>
/// Contexto inmutable de entrada para la evaluación pura de elegibilidad (HU-04.1, C5, C17, R22, R35).
/// </summary>
public sealed record ContextoVerificacionElegibilidad(
    CopiaPerfil CopiaPerfil,
    IReadOnlyCollection<CriterioElegibilidad> CriteriosCiclo,
    RestriccionesProgramaS2 RestriccionesPrograma,
    PromedioCertificado? PromedioCertificado = null);

/// <summary>
/// Resultado de evaluar un criterio individual mediante una especificación extensible.
/// </summary>
public sealed record ResultadoEvaluacionCriterio(
    bool Cumple,
    bool PendientePromedio,
    DetalleIncumplimientoElegibilidad? Incumplimiento)
{
    public static ResultadoEvaluacionCriterio Valido => new(true, false, null);
    public static ResultadoEvaluacionCriterio RequierePromedio => new(false, true, null);
    public static ResultadoEvaluacionCriterio Fallido(string codigoRegla, string mensaje)
        => new(false, false, new DetalleIncumplimientoElegibilidad(codigoRegla, mensaje));
}

/// <summary>
/// Especificación extensible para evaluar un tipo de criterio de elegibilidad del ciclo (patrón Specification, DDD §16.3).
/// </summary>
public interface IEvaluadorCriterioElegibilidad
{
    TipoCriterioElegibilidad TipoSoportado { get; }
    ResultadoEvaluacionCriterio Evaluar(CriterioElegibilidad criterio, ContextoVerificacionElegibilidad contexto);
}

/// <summary>
/// Servicio de dominio puro y extensible que evalúa elegibilidad básica sobre CopiaPerfil,
/// restricciones de programa (S2), condición en universidad aliada y criterios configurados del ciclo (HU-04.1, DDD §16.3).
/// </summary>
public sealed class VerificadorElegibilidad
{
    public const string CodigoUniversidadNoAliada = "UNIVERSIDAD_NO_ALIADA";
    public const string CodigoCondicionMatriculaInvalida = "CONDICION_MATRICULA_INVALIDA";
    public const string CodigoUniversidadNoElegible = "UNIVERSIDAD_NO_ELEGIBLE";
    public const string CodigoCarreraNoElegible = "CARRERA_NO_ELEGIBLE";
    public const string CodigoPromedioMinimo = "PROMEDIO_MINIMO";
    public const string CodigoUmbralIngreso = "UMBRAL_INGRESO";

    private readonly IReadOnlyDictionary<TipoCriterioElegibilidad, IEvaluadorCriterioElegibilidad> _evaluadores;

    public VerificadorElegibilidad(IEnumerable<IEvaluadorCriterioElegibilidad>? evaluadoresAdicionales = null)
    {
        var registro = new Dictionary<TipoCriterioElegibilidad, IEvaluadorCriterioElegibilidad>
        {
            [TipoCriterioElegibilidad.PROMEDIO_MINIMO] = new EvaluadorPromedioMinimo(),
            [TipoCriterioElegibilidad.CARRERA_ESPECIFICA] = new EvaluadorCarreraEspecifica(),
            [TipoCriterioElegibilidad.UMBRAL_INGRESO] = new EvaluadorUmbralIngreso()
        };

        if (evaluadoresAdicionales is not null)
        {
            foreach (var evaluador in evaluadoresAdicionales)
            {
                ArgumentNullException.ThrowIfNull(evaluador);
                registro[evaluador.TipoSoportado] = evaluador;
            }
        }

        _evaluadores = registro;
    }

    public ResultadoVerificacionElegibilidad Evaluar(ContextoVerificacionElegibilidad contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(contexto.CopiaPerfil);
        ArgumentNullException.ThrowIfNull(contexto.CriteriosCiclo);
        ArgumentNullException.ThrowIfNull(contexto.RestriccionesPrograma);

        var incumplimientos = new List<DetalleIncumplimientoElegibilidad>();
        var pendientePromedio = false;

        EvaluarCondicionUniversidadAliada(contexto, incumplimientos);
        EvaluarRestriccionesProgramaS2(contexto, incumplimientos);

        foreach (var criterio in contexto.CriteriosCiclo)
        {
            if (!_evaluadores.TryGetValue(criterio.Tipo, out var evaluador))
            {
                throw new ExcepcionDeDominio(
                    $"No existe un evaluador configurado para el criterio de elegibilidad '{criterio.Tipo}'.",
                    "CRITERIO_ELEGIBILIDAD_NO_SOPORTADO");
            }

            var resultadoCriterio = evaluador.Evaluar(criterio, contexto);
            if (resultadoCriterio.PendientePromedio)
            {
                pendientePromedio = true;
                continue;
            }

            if (!resultadoCriterio.Cumple && resultadoCriterio.Incumplimiento is not null)
            {
                AgregarSiNoExiste(incumplimientos, resultadoCriterio.Incumplimiento);
            }
        }

        var viaEntrada = contexto.PromedioCertificado?.ViaEntrada ?? ViaDatosAcademicos.NO_APLICA;
        var origenPromedio = contexto.PromedioCertificado?.Origen;
        var promedioEvaluado = contexto.PromedioCertificado?.Valor;

        if (incumplimientos.Count > 0)
        {
            return ResultadoVerificacionElegibilidad.NoElegible(
                new MotivoNoElegibilidad(incumplimientos),
                viaEntrada,
                origenPromedio,
                promedioEvaluado);
        }

        if (pendientePromedio)
        {
            return ResultadoVerificacionElegibilidad.PendienteDePromedio();
        }

        return ResultadoVerificacionElegibilidad.Elegible(viaEntrada, origenPromedio, promedioEvaluado);
    }

    public static string ConstruirMensajeCarreraNoElegible(string carrera)
        => $"La carrera {carrera} no está entre las carreras elegibles de esta convocatoria.";

    private static void EvaluarCondicionUniversidadAliada(
        ContextoVerificacionElegibilidad contexto,
        List<DetalleIncumplimientoElegibilidad> incumplimientos)
    {
        if (!contexto.RestriccionesPrograma.UniversidadAliadaActiva)
        {
            AgregarSiNoExiste(
                incumplimientos,
                new DetalleIncumplimientoElegibilidad(
                    CodigoUniversidadNoAliada,
                    "Tu universidad no se encuentra registrada como universidad aliada activa para esta convocatoria."));
        }

        if (!Enum.IsDefined(contexto.CopiaPerfil.Condicion))
        {
            AgregarSiNoExiste(
                incumplimientos,
                new DetalleIncumplimientoElegibilidad(
                    CodigoCondicionMatriculaInvalida,
                    "Tu condición académica debe ser Matriculado o Admitido en una universidad aliada."));
        }
    }

    private static void EvaluarRestriccionesProgramaS2(
        ContextoVerificacionElegibilidad contexto,
        List<DetalleIncumplimientoElegibilidad> incumplimientos)
    {
        var restricciones = contexto.RestriccionesPrograma;

        if (restricciones.UniversidadesElegibles.Count > 0 &&
            !restricciones.UniversidadesElegibles.Contains(contexto.CopiaPerfil.UniversidadId))
        {
            AgregarSiNoExiste(
                incumplimientos,
                new DetalleIncumplimientoElegibilidad(
                    CodigoUniversidadNoElegible,
                    "Tu universidad no está entre las universidades elegibles de esta convocatoria."));
        }

        if (restricciones.CarrerasElegibles.Count > 0)
        {
            var carreraPerfil = contexto.CopiaPerfil.Carrera.Trim();
            var carreraPermitida = restricciones.CarrerasElegibles.Any(c =>
                !string.IsNullOrWhiteSpace(c) &&
                string.Equals(c.Trim(), carreraPerfil, StringComparison.OrdinalIgnoreCase));

            if (!carreraPermitida)
            {
                AgregarSiNoExiste(
                    incumplimientos,
                    new DetalleIncumplimientoElegibilidad(
                        CodigoCarreraNoElegible,
                        ConstruirMensajeCarreraNoElegible(carreraPerfil)));
            }
        }
    }

    private static void AgregarSiNoExiste(
        List<DetalleIncumplimientoElegibilidad> lista,
        DetalleIncumplimientoElegibilidad detalle)
    {
        if (!lista.Any(d =>
                string.Equals(d.CodigoRegla, detalle.CodigoRegla, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(d.Mensaje, detalle.Mensaje, StringComparison.Ordinal)))
        {
            lista.Add(detalle);
        }
    }

    internal static decimal ParsearDecimal(string valor, string codigoError)
    {
        var normalizado = (valor ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(normalizado, NumberStyles.Number, CultureInfo.InvariantCulture, out var numero))
        {
            throw new ExcepcionDeDominio(
                $"El valor numérico '{valor}' del criterio de elegibilidad no es válido.",
                codigoError);
        }

        return numero;
    }

    internal static bool EvaluarOperadorNumerico(decimal actual, decimal umbral, OperadorCriterio operador)
        => operador switch
        {
            OperadorCriterio.MAYOR_O_IGUAL => actual >= umbral,
            OperadorCriterio.MENOR_O_IGUAL => actual <= umbral,
            OperadorCriterio.IGUAL => actual == umbral,
            _ => throw new ExcepcionDeDominio(
                $"El operador '{operador}' no es válido para criterios numéricos de elegibilidad.",
                "OPERADOR_CRITERIO_INCOMPATIBLE")
        };

    private sealed class EvaluadorPromedioMinimo : IEvaluadorCriterioElegibilidad
    {
        public TipoCriterioElegibilidad TipoSoportado => TipoCriterioElegibilidad.PROMEDIO_MINIMO;

        public ResultadoEvaluacionCriterio Evaluar(
            CriterioElegibilidad criterio,
            ContextoVerificacionElegibilidad contexto)
        {
            var umbral = ParsearDecimal(criterio.Valor, "CRITERIO_PROMEDIO_INVALIDO");

            if (contexto.PromedioCertificado is null)
            {
                return ResultadoEvaluacionCriterio.RequierePromedio;
            }

            var actual = contexto.PromedioCertificado.Valor.Valor;
            if (EvaluarOperadorNumerico(actual, umbral, criterio.Operador))
            {
                return ResultadoEvaluacionCriterio.Valido;
            }

            var actualTexto = actual.ToString("0.##", CultureInfo.InvariantCulture);
            var umbralTexto = umbral.ToString("0.##", CultureInfo.InvariantCulture);

            return ResultadoEvaluacionCriterio.Fallido(
                CodigoPromedioMinimo,
                $"Tu promedio certificado ({actualTexto}) no cumple el promedio mínimo requerido ({umbralTexto}) de esta convocatoria.");
        }
    }

    private sealed class EvaluadorCarreraEspecifica : IEvaluadorCriterioElegibilidad
    {
        public TipoCriterioElegibilidad TipoSoportado => TipoCriterioElegibilidad.CARRERA_ESPECIFICA;

        public ResultadoEvaluacionCriterio Evaluar(
            CriterioElegibilidad criterio,
            ContextoVerificacionElegibilidad contexto)
        {
            var carreraPerfil = contexto.CopiaPerfil.Carrera.Trim();

            var cumple = criterio.Operador switch
            {
                OperadorCriterio.IGUAL =>
                    string.Equals(carreraPerfil, criterio.Valor.Trim(), StringComparison.OrdinalIgnoreCase),
                OperadorCriterio.EN_LISTA =>
                    criterio.Valor
                        .Split([',', ';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Any(c => string.Equals(c, carreraPerfil, StringComparison.OrdinalIgnoreCase)),
                _ => throw new ExcepcionDeDominio(
                    $"El operador '{criterio.Operador}' no es válido para criterios de carrera.",
                    "OPERADOR_CRITERIO_INCOMPATIBLE")
            };

            return cumple
                ? ResultadoEvaluacionCriterio.Valido
                : ResultadoEvaluacionCriterio.Fallido(
                    CodigoCarreraNoElegible,
                    ConstruirMensajeCarreraNoElegible(carreraPerfil));
        }
    }

    private sealed class EvaluadorUmbralIngreso : IEvaluadorCriterioElegibilidad
    {
        public TipoCriterioElegibilidad TipoSoportado => TipoCriterioElegibilidad.UMBRAL_INGRESO;

        public ResultadoEvaluacionCriterio Evaluar(
            CriterioElegibilidad criterio,
            ContextoVerificacionElegibilidad contexto)
        {
            var umbral = ParsearDecimal(criterio.Valor, "CRITERIO_UMBRAL_INGRESO_INVALIDO");
            var actual = contexto.CopiaPerfil.IngresoFamiliar;

            if (EvaluarOperadorNumerico(actual, umbral, criterio.Operador))
            {
                return ResultadoEvaluacionCriterio.Valido;
            }

            var actualTexto = actual.ToString("0.##", CultureInfo.InvariantCulture);
            var umbralTexto = umbral.ToString("0.##", CultureInfo.InvariantCulture);

            return ResultadoEvaluacionCriterio.Fallido(
                CodigoUmbralIngreso,
                $"El ingreso familiar declarado ({actualTexto} {contexto.CopiaPerfil.MonedaIngreso}) no cumple el umbral de ingreso requerido ({umbralTexto}) de esta convocatoria.");
        }
    }
}
