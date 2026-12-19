namespace Ascenso.Contracts.Eventos;

public sealed record CicloPublicadoV1(
    Guid CicloId,
    Guid ProgramaId,
    string CodigoPeriodo,
    int CupoNuevos,
    DateOnly Apertura,
    DateOnly Cierre);

public sealed record PeriodoEvaluacionAbiertoV1(
    Guid CicloId,
    Guid ProgramaId,
    string CodigoPeriodo);

public sealed record PostulacionSeleccionadaV1(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid CicloId,
    string CodigoPeriodo,
    string OrigenSeleccion);

public sealed record SugerenciaListaEsperaV1(
    Guid CicloId,
    Guid ProgramaId,
    Guid PostulacionSugeridaId,
    int PuestoListaEspera);

/// <summary>
/// Postulación recibida (HU-01.1). Lleva la universidad y la carrera de la copia del perfil tomada al enviar,
/// para el reporte institucional de S6 (HU-34.1). Sin cédula ni datos socioeconómicos.
/// </summary>
public sealed record PostulacionRecibidaV1(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid CicloId,
    string CodigoPeriodo,
    Guid UniversidadId,
    string Carrera,
    DateTimeOffset RecibidaEnUtc);
