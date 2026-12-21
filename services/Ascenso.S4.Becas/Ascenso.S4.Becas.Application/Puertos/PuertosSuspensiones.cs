namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Suspensión vigente (no pausa) de una beca de los programas del coordinador, para su bandeja de suspensiones
/// (HU-21.3 paso 6). <see cref="RevisionAlcanzada"/> indica que ya comenzó, en UTC-4, el día de la fecha de revisión
/// (R20); una suspensión indefinida nunca la alcanza (HU-21.3 Escenario 3).
/// </summary>
public sealed record SuspensionVigenteProgramaDto(
    Guid BecaId,
    Guid ProgramaId,
    string? NombrePrograma,
    Guid PostulanteId,
    string? NombreBecario,
    string? Cedula,
    Guid SuspensionId,
    string Motivo,
    string AccionRequerida,
    DateOnly? FechaRevision,
    bool Indefinida,
    DateTimeOffset InicioUtc,
    bool RevisionAlcanzada,
    DateTimeOffset? AvisoRevisionEnviadoUtc);

/// <summary>
/// Lectura de las suspensiones vigentes en <c>s4_becas</c>, sin cargar el agregado (RF-21, HU-21.3). Está fuera de
/// <c>IBecaRepository</c> porque solo lista para la bandeja del coordinador.
/// </summary>
public interface IConsultaSuspensionesBeca
{
    /// <summary>
    /// Suspensiones abiertas de tipo suspensión de becas <c>Suspendida</c> de <paramref name="programas"/>, con la marca
    /// de revisión alcanzada calculada con <paramref name="hoyCaracas"/> (día completo en UTC-4).
    /// </summary>
    Task<IReadOnlyList<SuspensionVigenteProgramaDto>> ListarSuspensionesVigentesAsync(
        IReadOnlyCollection<Guid> programas,
        DateOnly hoyCaracas,
        CancellationToken ct = default);
}
