/**
 * Contratos de la línea de tiempo de una beca (S6, RF-28 · HU-28.1), copiados de `contracts/openapi.yaml` y de
 * `Application/CasosDeUso/LineaTiempo/LineaTiempoBeca.cs`. Solo lectura: no existe ninguna operación de escritura.
 */

export type CategoriaEventoLineaTiempo =
  | "OTORGAMIENTO"
  | "COMPROMISO"
  | "CAMBIO_ESTADO"
  | "SUSPENSION"
  | "INACTIVACION"
  | "DESEMBOLSO"
  | "SEGUIMIENTO_ACADEMICO"
  | "RENOVACION"
  | "OTRO";

/** Un evento, ya filtrado por S6 según la audiencia (coordinador o becario). */
export interface EventoLineaTiempoDto {
  eventoId: string;
  /** Fecha y hora ISO con desfase -04:00 (R20). */
  ocurridoEn: string;
  tipo: string;
  /** Nombre visible del evento, calculado por S6 («Desembolso confirmado», «Pausa rechazada»…). */
  etiqueta: string;
  /** Se guarda al proyectar y no distingue las fases de la pausa: no se usa como texto. */
  categoria: CategoriaEventoLineaTiempo | string;
  estadoAnterior?: string | null;
  estadoNuevo?: string | null;
  justificacion?: string | null;
  actorRol?: string | null;
  /** Campos de la lista blanca de S6, como texto (números y booleanos en texto JSON). */
  detalle: Record<string, string | null>;
}

export interface LineaTiempoBecaResponse {
  actualizadoEnUtc: string;
  becaId: string;
  programaId: string | null;
  eventos: EventoLineaTiempoDto[];
  total: number;
  pagina: number;
  tamanoPagina: number;
}

export interface EventoLineaTiempoResponse {
  actualizadoEnUtc: string;
  becaId: string;
  evento: EventoLineaTiempoDto;
}

export type OrdenLineaTiempo = "asc" | "desc";
