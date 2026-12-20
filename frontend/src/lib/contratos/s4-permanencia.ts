/**
 * Contratos de S4 para aplicar la consecuencia de un incumplimiento (RF-25, HU-25.2), copiados de
 * `ContratosConsecuencias.cs`, `ConsecuenciasPermanenciaController.cs` y `contracts/openapi.yaml` (design §1, rutas 8
 * a 11 de `mostrar-permanencia`).
 */

export type CodigoConsecuencia = "LLAMADO_ATENCION" | "SUSPENSION" | "REVOCACION";

/** Caso «No cumple» sin consecuencia (`GET /api/v1/becas/consecuencias/pendientes`). Sin mensaje de lista vacía. */
export interface CasoPendienteConsecuenciaDto {
  evaluacionCumplimientoId: string;
  becaId: string;
  programaId: string;
  postulanteId: string;
  nombreBecario?: string | null;
  estadoBeca: string;
  codigoPeriodo: string;
  condicionesIncumplidas: string[];
  detectadoUtc: string;
}

/** Opciones de un caso (`GET /api/v1/becas/{becaId}/consecuencias/opciones?evaluacionCumplimientoId=`). */
export interface OpcionesConsecuenciaDto {
  becaId: string;
  evaluacionCumplimientoId: string;
  estadoBeca: string;
  codigoPeriodo: string;
  condicionesIncumplidas: string[];
  /** Las que contempla la política vigente y admite el estado actual de la beca (E8). */
  consecuenciasDisponibles: string[];
  /** Con valor, el caso ya se resolvió. */
  consecuenciaAplicada?: string | null;
}

/** Cuerpo de `POST …/consecuencias/validar` (`ValidacionConsecuenciaRequest`). */
export interface ValidacionConsecuenciaRequest {
  evaluacionCumplimientoId: string;
  consecuencia: string;
  siguientePaso: string;
  justificacion: string;
  /** `AAAA-MM-DD`; nula en una suspensión la deja indefinida (HU-21.1). */
  fechaRevision: string | null;
}

/** Cuerpo de `POST …/consecuencias` (`AplicarConsecuenciaRequest`). `otp` solo para la revocación. */
export interface AplicarConsecuenciaRequest extends ValidacionConsecuenciaRequest {
  otp: { challengeId: string; codigo: string } | null;
  operationId: string;
}

/** Respuesta 200 de `POST …/consecuencias` (`ConsecuenciaAplicadaDto`). */
export interface ConsecuenciaAplicadaDto {
  becaId: string;
  estado: string;
  consecuencia: string;
  operationId: string;
  version: number;
}
