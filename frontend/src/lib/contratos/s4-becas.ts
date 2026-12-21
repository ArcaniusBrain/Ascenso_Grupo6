/** Resumen de una beca (`GET /api/v1/becas/{becaId}`, S4; design §5 de `preparar-base-frontend-becas`). */
export interface ResumenBecaDto {
  becaId: string;
  programaId: string;
  nombrePrograma: string | null;
  universidadId: string | null;
  postulanteId: string;
  nombreTitular: string | null;
  codigoPeriodo: string;
  estado: string;
  montoAprobado: number;
  montoRecibido: number;
  moneda: string;
  /** Periodos de los tramos, del primero al último (S4 no conoce el calendario). */
  periodos?: string[];
}

/** Fila del historial de becas (`GET /api/v1/becas/historial`, HU-18.1). */
export interface BecaHistorialItemDto {
  becaId: string;
  postulanteId: string;
  nombrePostulante: string;
  cedulaPostulante: string;
  programaId: string;
  nombrePrograma: string;
  alcance: string;
  periodo: string;
  montoPeriodo: number;
  moneda: string;
  estado: string;
  cuentaComoActiva: boolean;
}

export interface HistorialBecasResponse {
  items: BecaHistorialItemDto[];
  mensaje?: string | null;
}
