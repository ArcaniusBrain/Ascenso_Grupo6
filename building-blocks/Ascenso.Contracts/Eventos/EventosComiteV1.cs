namespace Ascenso.Contracts.Eventos;

// HU-31.1. La versión pertenece a la postulación. Una baja conserva su identidad.
public sealed record AsignacionEvaluadorActualizadaV1(Guid AsignacionId, Guid PostulacionId, Guid CicloId,
    Guid ProgramaId, string CodigoPeriodo, Guid EvaluadorId, bool Vigente, int Version, Guid? ReemplazaId);

public sealed record CierreEvaluacionFijadoV1(Guid CicloId, Guid ProgramaId, string CodigoPeriodo,
    DateOnly CierreRevision, int Version);

// La respuesta solo sirve para un intento concreto. No circulan notas, comentarios ni contactos.
public sealed record VerificarAvisoComiteV1(Guid EnvioId, Guid VerificacionId, Guid ProgramaId, Guid CicloId,
    Guid EvaluadorId, Guid? AsignacionId, DateOnly? CierreRevision, int AnticipacionDias);
public sealed record VigenciaAvisoComiteV1(Guid EnvioId, Guid VerificacionId, Guid EvaluadorId,
    bool Vigente, bool Pendiente, DateOnly DiaCaracas);