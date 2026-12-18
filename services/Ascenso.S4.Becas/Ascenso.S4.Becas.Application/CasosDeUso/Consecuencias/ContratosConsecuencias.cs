using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Consecuencias;

/// <summary>Caso pendiente de consecuencia que ve el coordinador del programa (HU-25.2 paso 1).</summary>
public sealed record CasoPendienteConsecuenciaDto(
    Guid EvaluacionCumplimientoId,
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string? NombreBecario,
    string EstadoBeca,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas,
    DateTimeOffset DetectadoUtc);

/// <summary>
/// Opciones de un caso (HU-25.2 pasos 2–3): condición incumplida, periodo y las consecuencias que contempla la política
/// vigente y que el estado actual de la beca admite (E8). <c>ConsecuenciaAplicada</c> indica si el caso ya se resolvió.
/// </summary>
public sealed record OpcionesConsecuenciaDto(
    Guid BecaId,
    Guid EvaluacionCumplimientoId,
    string EstadoBeca,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas,
    IReadOnlyList<string> ConsecuenciasDisponibles,
    string? ConsecuenciaAplicada);

/// <summary>Resultado de aplicar la consecuencia (design.md §5).</summary>
public sealed record ConsecuenciaAplicadaDto(
    Guid BecaId,
    string Estado,
    string Consecuencia,
    Guid OperationId,
    int Version);

internal static class ConsecuenciasComun
{
    public const string MensajeCasoNoEncontrado = "La evaluación de permanencia no existe para esta beca.";
    public const string MensajeConsecuenciaInvalida = "Indica una consecuencia válida: LLAMADO_ATENCION, SUSPENSION o REVOCACION.";

    /// <summary>Convierte el código del contrato (<c>openapi.yaml</c>) en la enumeración del dominio.</summary>
    public static Consecuencia Parsear(string? codigo) =>
        Enum.TryParse<Consecuencia>((codigo ?? string.Empty).Trim(), ignoreCase: false, out var tipo) &&
        Enum.IsDefined(tipo) &&
        !int.TryParse(codigo, out _)
            ? tipo
            : throw new ExcepcionDeDominio(MensajeConsecuenciaInvalida, "CONSECUENCIA_INVALIDA");

    /// <summary>Carga el caso proyectado de la beca; si no existe o es de otra beca, para el coordinador no existe.</summary>
    public static async Task<CasoIncumplimiento> CargarCasoAsync(
        IConsultaCasosIncumplimiento casos,
        Guid becaId,
        Guid evaluacionCumplimientoId,
        CancellationToken ct)
    {
        var caso = await casos.ObtenerAsync(evaluacionCumplimientoId, ct);
        if (caso is null || caso.BecaId != becaId)
        {
            throw new ExcepcionDeDominio(MensajeCasoNoEncontrado, "CASO_INCUMPLIMIENTO_NO_ENCONTRADO");
        }

        return new CasoIncumplimiento(
            caso.EvaluacionCumplimientoId,
            caso.BecaId,
            new CodigoPeriodo(caso.CodigoPeriodo),
            caso.CondicionesIncumplidas);
    }

    public static async Task<IReadOnlyCollection<Consecuencia>> CargarContempladasAsync(
        IConsultaPoliticasConsecuencias politicas,
        Guid programaId,
        CancellationToken ct) =>
        await politicas.ObtenerContempladasAsync(programaId, ct) ?? [];
}
