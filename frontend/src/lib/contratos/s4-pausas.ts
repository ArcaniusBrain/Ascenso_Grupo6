/**
 * Contratos de la pausa de la beca (RF-27, HU-27.1 y HU-27.2), copiados de los DTO reales de S4
 * (`PausasBecaController`, `ContratosPausas.cs`, `PuertosPausas.cs`) y del subconjunto de `ReporteAcademicoDto` de S5
 * que se muestra antes de reactivar (design D1 de `mostrar-pausa`).
 */

export type MotivoPausa = "LICENCIA_MEDICA" | "RETIRO_TEMPORAL";
export type EstadoSolicitudPausa = "PENDIENTE" | "APROBADA" | "RECHAZADA";
export type DecisionSolicitudPausa = "APROBAR" | "RECHAZAR";
export type ResultadoVerificacion = "FAVORABLE" | "NO_FAVORABLE";

/** Cuerpo de `POST /api/v1/becas/{becaId}/pausas`. Un motivo sin elegir viaja como `null` (S4 responde FA-5). */
export interface SolicitudPausaRequest {
  motivo: MotivoPausa | null;
  duracionMeses: number;
  explicacion: string | null;
}

/** Respuesta `201` de `POST /api/v1/becas/{becaId}/pausas`. */
export interface SolicitudPausaRegistrada {
  solicitudId: string;
  becaId: string;
  estado: EstadoSolicitudPausa | string;
  motivo: MotivoPausa | string;
  duracionMeses: number;
  solicitadaUtc: string;
  estadoBeca: string;
  version: number;
}

/** Una solicitud de pausa de la beca, con su resolución si ya la tiene. */
export interface SolicitudPausa {
  solicitudId: string;
  motivo: MotivoPausa | string;
  duracionMeses: number;
  explicacion: string;
  estado: EstadoSolicitudPausa | string;
  solicitadaUtc: string;
  resueltaUtc: string | null;
  justificacionResolucion: string | null;
  suspensionId: string | null;
}

/** Pausa en curso: la fecha de vencimiento es un `DateOnly` (AAAA-MM-DD), incluido ese día hasta las 23:59 (R20). */
export interface PausaVigente {
  suspensionId: string;
  inicioUtc: string;
  fechaVencimiento: string;
}

/** `GET /api/v1/becas/{becaId}/pausas`. */
export interface PausasBeca {
  becaId: string;
  /** Estado de la beca tal como lo nombra S4 (`Activa`, `Suspendida`, `Inactiva`…). */
  estado: string;
  pausaVigente: PausaVigente | null;
  solicitudes: SolicitudPausa[];
}

/** Fila de `GET /api/v1/becas/pausas/pendientes` (coordinador). */
export interface SolicitudPausaPendiente {
  solicitudId: string;
  becaId: string;
  programaId: string;
  postulanteId: string;
  nombreBecario: string | null;
  cedula: string | null;
  motivo: MotivoPausa | string;
  duracionMeses: number;
  explicacion: string;
  solicitadaUtc: string;
}

/** Fila de `GET /api/v1/becas/pausas/vigentes` (coordinador). */
export interface BecaEnPausa {
  becaId: string;
  programaId: string;
  postulanteId: string;
  nombreBecario: string | null;
  cedula: string | null;
  suspensionId: string;
  inicioUtc: string;
  fechaVencimiento: string;
}

/** Cuerpo de `POST /api/v1/becas/{becaId}/pausas/{solicitudId}/resolver`. */
export interface ResolverSolicitudPausaRequest {
  decision: DecisionSolicitudPausa | null;
  justificacion: string | null;
}

/** Cuerpo de `POST /api/v1/becas/{becaId}/reactivar-tras-pausa`. */
export interface ReactivarTrasPausaRequest {
  verificacion: ResultadoVerificacion | null;
  justificacion: string | null;
}

/** Respuesta de resolver y reactivar: `estado` es el de la beca después de la operación. */
export interface OperacionBecaConfirmada {
  id: string;
  estado: string;
  correlationId: string;
  version: number;
}

/** Subconjunto de `ReporteAcademicoDto` de S5 (`GET /api/v1/reportes-academicos?becaId=`). */
export interface ReporteAcademico {
  reporteId: string;
  becaId: string;
  codigoPeriodo: string;
  promedio: number;
  materiasAprobadas: number;
  materiasReprobadas: number;
  /** Texto de la matrícula tal como se reportó. */
  estadoMatricula: string;
  estadoMatriculaClasificado: string;
  origen: string;
  origenDescripcion: string;
  autorId: string;
  entregadoUtc: string;
  tardio: boolean;
}
