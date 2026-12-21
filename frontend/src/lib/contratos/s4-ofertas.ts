/**
 * Contratos de ofertas y compromiso de S4 (`contracts/openapi.yaml`; mostrar-ofertas-compromiso-historial). El
 * historial de becas está en `s4-becas.ts` (base).
 */

export type EstadoOfertaVisible = "Pendiente" | "Aceptada" | "Rechazada" | "Expirada";

export interface CondicionesOfertaDto {
  promedioMinimo: number;
  horasServicio: number;
  reportesExigidos: string;
}

/** `GET /api/v1/ofertas/{ofertaId}` (`DetalleOfertaRespuesta`). */
export interface DetalleOfertaDto {
  ofertaId: string;
  postulacionId: string;
  postulanteId: string;
  programaId: string;
  nombrePrograma: string | null;
  universidadId: string;
  cicloId: string;
  reservaId: string;
  codigoPeriodo: string;
  montoPorPeriodo: number;
  montoTotal: number;
  moneda: string;
  duracionPeriodos: number;
  exigeCompromiso: boolean;
  condiciones: CondicionesOfertaDto;
  /** `AAAA-MM-DD`. */
  fechaLimite: string;
  cartaReferencia: string | null;
  estado: EstadoOfertaVisible | string;
  estaExpirada: boolean;
  puedeResponder: boolean;
  mensajeEstado: string | null;
  version: number;
}

/** `GET /api/v1/ofertas/mias` (`OfertaPropia`). */
export interface OfertaPropiaDto {
  ofertaId: string;
  programaId: string;
  nombrePrograma: string | null;
  codigoPeriodo: string;
  fechaLimite: string;
  estado: EstadoOfertaVisible | string;
  puedeResponder: boolean;
}

/** Oferta de una postulación seleccionada (`OfertaDePostulacion`). */
export interface OfertaDePostulacionDto {
  ofertaId: string;
  estado: EstadoOfertaVisible | string;
  fechaLimite: string;
}

/** `GET /api/v1/ofertas/candidatas?programaId=` (`PostulacionCandidata`). */
export interface PostulacionCandidataDto {
  postulacionId: string;
  postulanteId: string;
  nombrePostulante: string | null;
  cedula: string | null;
  cicloId: string;
  codigoPeriodo: string;
  estadoPostulacion: string;
  origenSeleccion: string;
  oferta: OfertaDePostulacionDto | null;
  puedeGenerarOferta: boolean;
}

/** `POST /api/v1/ofertas` (`OfertaRequest`). */
export interface EmitirOfertaRequest {
  postulacionId: string;
  /** `AAAA-MM-DD`. */
  fechaLimite: string;
  operationId: string;
}

export interface OfertaEmitidaRespuesta {
  ofertaId: string;
  reservaId: string;
  estado: string;
}

/** `POST /api/v1/ofertas/{ofertaId}/aceptar` (`OfertaAceptadaRespuesta`). */
export interface OfertaAceptadaRespuesta {
  id: string;
  estado: string;
  correlationId: string;
  version: number;
  becaId: string | null;
  estadoBeca: string | null;
  /** «Firmar compromiso» o null si la beca quedó Activa. */
  siguientePaso: string | null;
}

/** `POST /api/v1/ofertas/{ofertaId}/rechazar`. */
export interface RechazarOfertaRequest {
  justificacion: string;
}

export type EstadoCompromiso = "NoExigido" | "Pendiente" | "Firmado";

/** `GET /api/v1/becas/{becaId}/compromiso` (`EstadoCompromisoBecaResponse`). */
export interface EstadoCompromisoBecaDto {
  becaId: string;
  postulanteId: string;
  programaId: string;
  estadoBeca: string;
  estadoCompromiso: EstadoCompromiso | string;
  exigeCompromiso: boolean;
  pendiente: boolean;
  firmado: boolean;
  condiciones: string | null;
  firmadoEnUtc: string | null;
  puedeFirmar: boolean;
  version: number;
}

/** `POST /api/v1/becas/{becaId}/compromiso/firmar`. */
export interface CompromisoFirmadoDto {
  becaId: string;
  estadoBeca: string;
  condiciones: string;
  firmadoEnUtc: string;
  correlationId: string;
  version: number;
}
