import type {
  RegistrarExcepcionRenovacionCuerpo,
  ResolverRenovacionCuerpo,
  SolicitudRenovacionDetalleDto,
} from "@/lib/contratos/s4-renovacion";

/** Nota del monto (propuesto, R31): el coordinador no lo cambia (Anexo B HU-26.2 #4). */
export const NOTA_MONTO = "Monto fijado al solicitar: el del último periodo de la beca.";

/** Nota del compromiso en el presupuesto (propuestos, R32). */
export function notaCompromiso(excedeDuracionOriginal: boolean): string {
  return excedeDuracionOriginal
    ? "Comprometido en el presupuesto al solicitar (excede la duración original)."
    : "Cubierto por la reserva de la oferta.";
}

/** Si falla el presupuesto de S2, la decisión sigue disponible (propuesto, design §6). */
export const SIN_PRESUPUESTO = "No se pudo cargar el presupuesto del programa.";

export type Decision = "aprobar" | "rechazar";

/** Solo una solicitud pendiente admite decisión; S4 vuelve a comprobarlo («La solicitud de renovación ya fue resuelta.»). */
export function admiteDecision(detalle: Pick<SolicitudRenovacionDetalleDto, "solicitud">): boolean {
  return detalle.solicitud.estado.trim().toUpperCase() === "PENDIENTE";
}

export function rutaDecision(becaId: string, solicitudId: string, decision: Decision): string {
  return `/api/v1/becas/${encodeURIComponent(becaId)}/renovaciones/${encodeURIComponent(solicitudId)}/${decision}`;
}

/** La justificación va tal cual: S4 valida el largo («al menos 3 caracteres», design §5). */
export function cuerpoDecision(justificacion: string, operationId: string): ResolverRenovacionCuerpo {
  return { justificacion, operationId };
}

export function rutaExcepcion(becaId: string): string {
  return `/api/v1/becas/${encodeURIComponent(becaId)}/renovaciones/excepciones`;
}

/** Sin justificación, S4 responde «Justifica la excepción.» (HU-26.2 E12). */
export function cuerpoExcepcion(codigoPeriodo: string, justificacion: string, operationId: string): RegistrarExcepcionRenovacionCuerpo {
  return { codigoPeriodo, justificacion, operationId };
}
