using Ascenso.SharedKernel.Seguridad;

// Contratos HTTP de entrada/salida de S1 en el espacio de nombres global para preservar
// compatibilidad directa con las pruebas de integración existentes.
public sealed record CrearTipoUsuarioRequest(
    string? Nombre,
    IReadOnlyCollection<string>? Permisos,
    bool AccesoFinancieroODecision = false,
    bool EsEnlaceUniversidad = false);

public sealed record ActualizarPermisosRequest(
    IReadOnlyCollection<string> Permisos,
    bool? AccesoFinancieroODecision = null);

public sealed record CrearUsuarioInternoRequest(
    string Cedula,
    string NombreCompleto,
    string Correo,
    string Telefono,
    IReadOnlyCollection<Guid>? TipoUsuarioIds,
    CanalCodigo CanalPreferido = CanalCodigo.CORREO,
    IReadOnlyCollection<Guid>? ProgramasAsignados = null,
    Guid? UniversidadId = null,
    bool EsEvaluadorExterno = false,
    string? ContrasenaTemporal = null);

public sealed record CambiarRolesRequest(IReadOnlyCollection<Guid> TipoUsuarioIds);
public sealed record LoginRequest(string Correo, string Contrasena);
public sealed record Verificar2FaRequest(Guid DesafioId, string? Codigo);
public sealed record Reenviar2FaRequest(Guid UsuarioId);
public sealed record Recuperar2FaRequest(string Correo);
public sealed record ChallengeRequest(TipoOperacionSensible Operacion, string ResourceId, CanalCodigo Canal);
public sealed record ChallengeResponse(Guid ChallengeId, DateTimeOffset ExpiraEnUtc);
public sealed record OtpInternoCommandRequest(
    Guid UsuarioId,
    TipoOperacionSensible Operacion,
    string RecursoId,
    Guid ChallengeId,
    string Codigo,
    Guid OperationId);
public sealed record OtpInternoResponseDto(bool Consumido, Guid ChallengeId);
