namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Configuración de compromiso proyectada localmente en S4 desde el programa en S2 (HU-17.1 -> HU-17.2).
/// Se mantiene separada de las condiciones de permanencia académica (promedio mínimo, horas y reportes).
/// </summary>
public sealed record CompromisoProgramaDto(
    Guid ProgramaId,
    bool ExigeCompromiso,
    string? CondicionesCompromiso);

/// <summary>
/// Puerto de consulta de la configuración de compromiso del programa en la proyección local de S4 (ADR-05).
/// </summary>
public interface IConsultaCompromisoPrograma
{
    Task<CompromisoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
}
