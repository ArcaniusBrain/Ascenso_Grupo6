/**
 * Contratos de la gestión del estado de la beca en S4 (RF-21, RF-22), copiados de `contracts/openapi.yaml`
 * (`mostrar-gestion-estado-beca`, design D1 y D6). Los bloques de pausas (RF-27) y de permanencia (RF-25) los importan
 * de aquí en vez de duplicarlos.
 */

/** Acción de la máquina de estados de la beca (`AccionBeca.accion`). */
export type NombreAccionBeca = "Suspender" | "Reanudar" | "Revocar" | "ReactivarTrasPausa";

export interface AccionBecaDto {
  accion: NombreAccionBeca;
  disponible: boolean;
  motivoNoDisponible?: string | null;
}

/** `GET /api/v1/becas/{becaId}/acciones` (`AccionesBecaResponse`). */
export interface AccionesBecaResponse {
  becaId: string;
  estado: string;
  acciones: AccionBecaDto[];
}

export type TipoSuspension = "SUSPENSION" | "PAUSA";

/** `GET /api/v1/becas/{becaId}/suspension` (`SuspensionVigenteResponse`); sin suspensión, 404 `SUSPENSION_NO_VIGENTE`. */
export interface SuspensionVigenteResponse {
  becaId: string;
  suspensionId: string;
  tipo: TipoSuspension;
  motivo: string;
  accionRequerida: string;
  /** `AAAA-MM-DD` en UTC-4; null si es indefinida. */
  fechaRevision?: string | null;
  indefinida: boolean;
  inicioUtc: string;
}

/** `POST /api/v1/becas/{becaId}/suspender` (`SuspensionRequest`). */
export interface SuspensionRequest {
  motivo: string;
  accionRequerida: string;
  fechaRevision: string | null;
  indefinida: boolean;
}

/** `POST /api/v1/becas/{becaId}/reanudar` (`ReanudacionRequest`). */
export interface ReanudacionRequest {
  justificacion: string;
}

/** `POST /api/v1/becas/{becaId}/revocacion/validar` (`RevocacionValidacionRequest`): 204 si procede. */
export interface RevocacionValidacionRequest {
  motivo: string;
  incumplimientoGrave: boolean;
}

/** `POST /api/v1/becas/{becaId}/revocar` (`RevocacionRequest`): `justificacion` es el motivo de la revocación. */
export interface RevocacionRequest {
  justificacion: string;
  incumplimientoGrave: boolean;
  operationId: string;
  otp: { challengeId: string; codigo: string };
}

/** Respuesta de suspender, reanudar y revocar (`OperacionConfirmada`). */
export interface OperacionConfirmada {
  id: string;
  estado: string;
  correlationId: string;
  version?: number;
}

/** Fila de `GET /api/v1/becas/suspensiones/vigentes` (`SuspensionVigentePrograma`, HU-21.3). */
export interface SuspensionVigentePrograma {
  becaId: string;
  programaId: string;
  nombrePrograma?: string | null;
  postulanteId: string;
  nombreBecario?: string | null;
  cedula?: string | null;
  suspensionId: string;
  motivo: string;
  accionRequerida: string;
  fechaRevision?: string | null;
  indefinida: boolean;
  inicioUtc: string;
  /** Ya comenzó, en UTC-4, el día de la fecha de revisión (R20). */
  revisionAlcanzada: boolean;
  avisoRevisionEnviadoUtc?: string | null;
}
