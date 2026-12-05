namespace Ascenso.S5.SeguimientoAcademico.Application.Puertos;

/// <summary>
/// Actor autenticado resuelto en el borde HTTP de S5 (claims o cabeceras X-Actor-* detrás de YARP).
/// <c>UniversidadId</c> identifica la universidad del enlace (HU-24.2); <c>ProgramasAsignados</c>, los programas
/// del coordinador (HU-37.1).
/// </summary>
public sealed record ActorActual(
    Guid UsuarioId,
    string Rol,
    IReadOnlyCollection<Guid>? ProgramasAsignados = null,
    Guid? UniversidadId = null);
