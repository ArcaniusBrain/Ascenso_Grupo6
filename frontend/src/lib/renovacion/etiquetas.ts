import type { TonoEstado } from "@/components/ui/Estado";

/**
 * Etiquetas y tonos de la renovación (design §6): el color sube con el avance y el ámbar solo avisa. Sin reglas de
 * negocio: el estado siempre lo da S4.
 */

const SOLICITUD: Record<string, { texto: string; tono: TonoEstado }> = {
  PENDIENTE: { texto: "Pendiente", tono: "info" },
  APROBADA: { texto: "Aprobada", tono: "exito" },
  RECHAZADA: { texto: "Rechazada", tono: "neutro" },
};

const VENTANA: Record<string, { texto: string; tono: TonoEstado }> = {
  PROXIMA: { texto: "Próxima", tono: "neutro" },
  ABIERTA: { texto: "Abierta", tono: "acento" },
  CERRADA: { texto: "Cerrada", tono: "neutro" },
};

const EVALUACION: Record<string, { texto: string; tono: TonoEstado }> = {
  CUMPLE: { texto: "Cumple", tono: "exito" },
  NO_CUMPLE: { texto: "No cumple", tono: "alerta" },
};

function capitalizar(texto: string): string {
  const limpio = texto.trim().toLowerCase().replace(/_/g, " ");
  return limpio.charAt(0).toUpperCase() + limpio.slice(1);
}

export function estadoSolicitud(estado: string): { texto: string; tono: TonoEstado } {
  return SOLICITUD[estado.trim().toUpperCase()] ?? { texto: capitalizar(estado), tono: "neutro" };
}

export function estadoVentana(estado: string): { texto: string; tono: TonoEstado } {
  return VENTANA[estado.trim().toUpperCase()] ?? { texto: capitalizar(estado), tono: "neutro" };
}

/** Resultado de la última evaluación de cumplimiento; sin evaluación, «Sin evaluación» en gris. */
export function estadoEvaluacion(resultado: string | null | undefined): { texto: string; tono: TonoEstado } {
  if (!resultado) {
    return { texto: "Sin evaluación", tono: "neutro" };
  }
  return EVALUACION[resultado.trim().toUpperCase()] ?? { texto: capitalizar(resultado), tono: "neutro" };
}
