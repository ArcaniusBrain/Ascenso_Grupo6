namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Actor autenticado resuelto en el borde HTTP de S4 (claims o cabeceras X-Actor-* detrás de YARP).
/// </summary>
public sealed record ActorActual(
    Guid UsuarioId,
    string Rol,
    IReadOnlyCollection<Guid>? ProgramasAsignados = null,
    string? Cedula = null,
    string? Nombre = null);
