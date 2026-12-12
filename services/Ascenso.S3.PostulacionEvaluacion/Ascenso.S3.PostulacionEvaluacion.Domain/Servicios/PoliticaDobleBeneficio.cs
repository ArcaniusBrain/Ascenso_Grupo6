namespace Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;

/// <summary>
/// Alcance económico de un programa de becas para la prevención de doble beneficio (C2, C17).
/// </summary>
public enum AlcancePrograma
{
    Parcial = 1,
    Completo = 2
}

/// <summary>
/// Estados posibles de una beca reportada por S4 al evaluar prevención de doble beneficio (HU-01.2, C2, S6).
/// </summary>
public enum EstadoBeneficioVigente
{
    Otorgada = 1,
    Activa = 2,
    Suspendida = 3,
    Renovada = 4,
    Concluida = 5,
    Revocada = 6,
    Inactiva = 7
}

/// <summary>
/// Beneficio existente reportado por S4 para un postulante.
/// </summary>
public sealed record BeneficioExistente(
    Guid? BecaId,
    Guid? ProgramaId,
    string CodigoPeriodo,
    AlcancePrograma Alcance,
    decimal MontoPeriodo,
    string Moneda,
    EstadoBeneficioVigente Estado);

/// <summary>
/// Datos del programa destino requeridos para evaluar las tres capas de prevención de doble beneficio.
/// </summary>
public sealed record ProgramaDestinoEvaluacion(
    Guid ProgramaId,
    string CodigoPeriodo,
    AlcancePrograma Alcance,
    bool PermiteAcumulacion,
    decimal MontoPeriodo,
    string Moneda);

/// <summary>
/// Contexto de beneficios del postulante devuelto por S4 (incluye marca defensiva para respuestas sin detalle completo).
/// </summary>
public sealed record ContextoBeneficiosPostulante(
    IReadOnlyCollection<BeneficioExistente> Beneficios,
    bool DetalleIncompletoConBecaActiva = false);

/// <summary>
/// Resultado de la evaluación de las tres capas de prevención de doble beneficio (HU-01.2).
/// </summary>
public sealed record ResultadoDobleBeneficio(
    bool Permitido,
    string? CodigoError,
    string? Mensaje,
    int? CapaBloqueo);

/// <summary>
/// Servicio de dominio puro que evalúa simultáneamente las tres capas de prevención de doble beneficio (HU-01.2, C2, C3, C17, S6):
/// - Estados activos considerados: { Otorgada, Activa, Suspendida, Renovada } (excluye Concluida, Revocada, Inactiva).
/// - Capa 1 (nivel programa): si existe beca activa en el periodo y !PermiteAcumulacion → bloquea con mensaje literal.
/// - Capa 2 (nivel Fundación): nunca dos programas con Alcance == Completo en el mismo periodo (sin anulación por PermiteAcumulacion).
/// - Capa 3 (nivel Fundación): suma de becas activas + monto del programa destino <= costo de matrícula vigente del periodo.
/// </summary>
public static class PoliticaDobleBeneficio
{
    public const string CodigoCapa1NoAcumulable = "DOBLE_BENEFICIO_NO_ACUMULABLE";
    public const string CodigoCapa2ProgramaCompleto = "DOBLE_BENEFICIO_PROGRAMA_COMPLETO";
    public const string CodigoCapa3TopeMatricula = "DOBLE_BENEFICIO_TOPE_MATRICULA";
    public const string CodigoDetalleIncompleto = "DOBLE_BENEFICIO_DETALLE_INCOMPLETO";

    public static bool EsEstadoActivo(EstadoBeneficioVigente estado)
        => estado is EstadoBeneficioVigente.Otorgada
            or EstadoBeneficioVigente.Activa
            or EstadoBeneficioVigente.Suspendida
            or EstadoBeneficioVigente.Renovada;

    public static bool TryParseEstado(string? valor, out EstadoBeneficioVigente estado)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            estado = default;
            return false;
        }

        return Enum.TryParse(valor.Trim(), ignoreCase: true, out estado);
    }

    public static AlcancePrograma ParseAlcance(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return AlcancePrograma.Parcial;
        }

        return Enum.TryParse<AlcancePrograma>(valor.Trim(), ignoreCase: true, out var parsed)
            ? parsed
            : AlcancePrograma.Parcial;
    }

    public static ResultadoDobleBeneficio Evaluar(
        ProgramaDestinoEvaluacion programaDestino,
        ContextoBeneficiosPostulante contextoBeneficios,
        decimal? costoMatriculaVigente)
    {
        ArgumentNullException.ThrowIfNull(programaDestino);
        ArgumentNullException.ThrowIfNull(contextoBeneficios);

        var codigoPeriodo = (programaDestino.CodigoPeriodo ?? string.Empty).Trim().ToUpperInvariant();

        var beneficiosActivosEnPeriodo = contextoBeneficios.Beneficios
            .Where(b =>
                string.Equals((b.CodigoPeriodo ?? string.Empty).Trim(), codigoPeriodo, StringComparison.OrdinalIgnoreCase) &&
                EsEstadoActivo(b.Estado))
            .ToList();

        // Estrategia defensiva (design.md §4): si S4 reportó tieneBecaActiva = true sin arreglo de detalle,
        // bloquear conservadoramente en Capa 1 o impedir pasar en silencio una restricción de Capa 2/3.
        if (contextoBeneficios.DetalleIncompletoConBecaActiva && beneficiosActivosEnPeriodo.Count == 0)
        {
            if (!programaDestino.PermiteAcumulacion)
            {
                return new ResultadoDobleBeneficio(
                    Permitido: false,
                    CodigoError: CodigoCapa1NoAcumulable,
                    Mensaje: MensajeCapa1(codigoPeriodo),
                    CapaBloqueo: 1);
            }

            if (programaDestino.Alcance == AlcancePrograma.Completo)
            {
                return new ResultadoDobleBeneficio(
                    Permitido: false,
                    CodigoError: CodigoCapa2ProgramaCompleto,
                    Mensaje: $"Ya registras una beca activa en el periodo {codigoPeriodo} y no es posible confirmar la compatibilidad con un programa completo.",
                    CapaBloqueo: 2);
            }

            return new ResultadoDobleBeneficio(
                Permitido: false,
                CodigoError: CodigoDetalleIncompleto,
                Mensaje: $"Ya registras una beca activa en el periodo {codigoPeriodo} y no se dispone del detalle suficiente para validar los límites de acumulación.",
                CapaBloqueo: 1);
        }

        if (beneficiosActivosEnPeriodo.Count == 0)
        {
            return new ResultadoDobleBeneficio(
                Permitido: true,
                CodigoError: null,
                Mensaje: null,
                CapaBloqueo: null);
        }

        // Capa 1 (nivel programa): si el programa no permite acumulación, cualquier beca activa en el periodo bloquea.
        if (!programaDestino.PermiteAcumulacion)
        {
            return new ResultadoDobleBeneficio(
                Permitido: false,
                CodigoError: CodigoCapa1NoAcumulable,
                Mensaje: MensajeCapa1(codigoPeriodo),
                CapaBloqueo: 1);
        }

        // Capa 2 (nivel Fundación): nunca dos programas completos en el mismo periodo (C2, C17).
        if (programaDestino.Alcance == AlcancePrograma.Completo &&
            beneficiosActivosEnPeriodo.Any(b => b.Alcance == AlcancePrograma.Completo))
        {
            return new ResultadoDobleBeneficio(
                Permitido: false,
                CodigoError: CodigoCapa2ProgramaCompleto,
                Mensaje: $"No es posible acumular dos becas de programas completos en el periodo {codigoPeriodo}.",
                CapaBloqueo: 2);
        }

        // Capa 3 (nivel Fundación): la suma de beneficios activos más el monto del programa destino
        // no puede superar el costo de matrícula vigente de la universidad para ese periodo (C3, S6).
        if (costoMatriculaVigente.HasValue && costoMatriculaVigente.Value > 0m)
        {
            var sumaActivas = beneficiosActivosEnPeriodo.Sum(b => b.MontoPeriodo);
            var totalProyectado = sumaActivas + programaDestino.MontoPeriodo;
            if (totalProyectado > costoMatriculaVigente.Value)
            {
                return new ResultadoDobleBeneficio(
                    Permitido: false,
                    CodigoError: CodigoCapa3TopeMatricula,
                    Mensaje: $"La suma de tus becas activas y el monto del programa supera el costo de matrícula vigente del periodo {codigoPeriodo}.",
                    CapaBloqueo: 3);
            }
        }

        return new ResultadoDobleBeneficio(
            Permitido: true,
            CodigoError: null,
            Mensaje: null,
            CapaBloqueo: null);
    }

    public static string MensajeCapa1(string codigoPeriodo)
        => $"Ya tienes una beca activa en el periodo {codigoPeriodo}. Este programa no permite acumular becas.";
}
