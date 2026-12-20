/**
 * Contratos de la renovación de becas (RF-26, HU-26.1 y HU-26.2), copiados de los DTO de S4
 * (`Ascenso.S4.Becas.Application/CasosDeUso/Renovaciones` y `Puertos/PuertosRenovaciones.cs`). Los DTO de S4 mandan
 * sobre `contracts/openapi.yaml` (design §2 de `mostrar-renovacion`).
 */

export type EstadoVentanaRenovacion = "PROXIMA" | "ABIERTA" | "CERRADA";
export type EstadoSolicitudRenovacion = "PENDIENTE" | "APROBADA" | "RECHAZADA";
export type FiltroEstadoSolicitud = EstadoSolicitudRenovacion | "TODAS";
export type ResultadoCumplimiento = "CUMPLE" | "NO_CUMPLE";

/** `VentanaRenovacionDto`: `apertura` y `cierre` son `DateOnly` («AAAA-MM-DD»). */
export interface VentanaRenovacionDto {
  ventanaId: string;
  programaId: string;
  codigoPeriodo: string;
  apertura: string;
  cierre: string;
  /** Calculado por S4 en UTC-4, con el día de cierre incluido hasta las 23:59 (R20). */
  estadoVentana: EstadoVentanaRenovacion | string;
  definidaUtc: string;
}

/** `SolicitudRenovacionDto`. */
export interface SolicitudRenovacionDto {
  solicitudId: string;
  becaId: string;
  estado: EstadoSolicitudRenovacion | string;
  codigoPeriodo: string;
  montoComprometido: number;
  moneda: string;
  excedeDuracionOriginal: boolean;
  solicitadaUtc: string;
}

/** `GET /api/v1/becas/{becaId}/renovacion`: la ventana vigente del programa de la beca y su solicitud. */
export interface RenovacionBecaDto {
  becaId: string;
  /** Estado de la beca tal como lo escribe S4 («Activa», «Suspendida»…). */
  estadoBeca: string;
  ventana: VentanaRenovacionDto | null;
  solicitud: SolicitudRenovacionDto | null;
  /** Sin ventana: «Aún no hay una ventana de renovación definida para tu programa.» */
  mensaje: string | null;
}

/** Fila de `GET /api/v1/becas/renovaciones/solicitudes` (HU-26.2 paso 1). */
export interface SolicitudRenovacionResumenDto {
  solicitudId: string;
  becaId: string;
  programaId: string;
  nombreBecario: string;
  codigoPeriodo: string;
  estado: EstadoSolicitudRenovacion | string;
  montoComprometido: number;
  moneda: string;
  excedeDuracionOriginal: boolean;
  solicitadaUtc: string;
  resultadoCumplimiento: ResultadoCumplimiento | string | null;
  periodoCumplimiento: string | null;
}

export interface ListaSolicitudesRenovacionDto {
  items: SolicitudRenovacionResumenDto[];
}

export interface UltimaEvaluacionDto {
  resultado: ResultadoCumplimiento | string;
  codigoPeriodo: string;
  evaluadoUtc: string;
}

/** `GET /api/v1/becas/{becaId}/renovaciones/{solicitudId}` (HU-26.2 pasos 1 y 2). */
export interface SolicitudRenovacionDetalleDto {
  solicitud: SolicitudRenovacionDto;
  estadoBeca: string;
  ultimaEvaluacion: UltimaEvaluacionDto | null;
  justificacionResolucion: string | null;
  resueltaUtc: string | null;
}

/** Respuesta de `POST …/aprobar` y `POST …/rechazar`. */
export interface ResolucionRenovacionDto {
  solicitudId: string;
  becaId: string;
  estadoSolicitud: EstadoSolicitudRenovacion | string;
  estadoBeca: string;
  operationId: string;
  version: number;
}

export interface BecaSinSolicitudDto {
  becaId: string;
  nombreBecario: string;
  estado: string;
  tieneExcepcion: boolean;
}

/** `GET /api/v1/becas/renovaciones/ventanas/{ventanaId}/becas-sin-solicitud` (HU-26.2 paso 6). */
export interface BecasSinSolicitudDto {
  ventanaId: string;
  codigoPeriodo: string;
  estadoVentana: EstadoVentanaRenovacion | string;
  items: BecaSinSolicitudDto[];
  mensaje: string | null;
}

export interface ExcepcionRenovacionDto {
  excepcionId: string;
  becaId: string;
  codigoPeriodo: string;
  justificacion: string;
  registradaUtc: string;
  estadoBeca: string;
}

/** Cuerpo de `POST /api/v1/becas/{becaId}/renovaciones`. */
export interface SolicitarRenovacionCuerpo {
  codigoPeriodo: string;
  operationId: string;
}

/** Cuerpo de `POST /api/v1/becas/renovaciones/ventanas`. */
export interface DefinirVentanaRenovacionCuerpo {
  programaId: string;
  codigoPeriodo: string;
  apertura: string;
  cierre: string;
}

/** Cuerpo de `POST …/aprobar` y `POST …/rechazar`. */
export interface ResolverRenovacionCuerpo {
  justificacion: string;
  operationId: string;
}

/** Cuerpo de `POST /api/v1/becas/{becaId}/renovaciones/excepciones`. */
export interface RegistrarExcepcionRenovacionCuerpo {
  codigoPeriodo: string;
  justificacion: string;
  operationId: string;
}
