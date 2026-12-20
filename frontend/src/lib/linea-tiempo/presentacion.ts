import type { TonoEstado } from "@/components/ui/Estado";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";
import { formatearMoneda } from "@/lib/formato";
import { fechaCorta } from "@/lib/linea-tiempo/fechas";

function valor(detalle: EventoLineaTiempoDto["detalle"] | undefined, clave: string): string | null {
  const v = detalle?.[clave];
  return typeof v === "string" && v.trim() !== "" ? v : null;
}

/** Monto del detalle con su moneda («$ 500»), o null si no hay un número. */
export function montoDetalle(detalle: EventoLineaTiempoDto["detalle"] | undefined, clave = "monto"): string | null {
  const monto = valor(detalle, clave);
  if (monto === null || !Number.isFinite(Number(monto))) {
    return null;
  }
  return formatearMoneda(Number(monto), valor(detalle, "moneda") ?? "USD");
}

/**
 * Texto de una fila (design D4): la etiqueta de S6 más un complemento corto, el monto en los desembolsos
 * («Desembolso confirmado, $ 500», Figma 26:772) o el periodo («Reporte académico, periodo 2026-2»).
 * Nunca se usa `categoria`: no distingue las fases de la pausa.
 */
export function textoFila(evento: Pick<EventoLineaTiempoDto, "etiqueta" | "detalle">): string {
  const monto = montoDetalle(evento.detalle);
  if (monto) {
    return `${evento.etiqueta}, ${monto}`;
  }
  const periodo = valor(evento.detalle, "codigoPeriodo") ?? valor(evento.detalle, "periodo");
  return periodo ? `${evento.etiqueta}, periodo ${periodo}` : evento.etiqueta;
}

/** Nombre accesible del enlace de una fila: «Desembolso confirmado, $ 500, 15 nov 2026. Ver detalle». */
export function nombreAccesibleFila(evento: Pick<EventoLineaTiempoDto, "etiqueta" | "detalle" | "ocurridoEn">): string {
  return `${textoFila(evento)}, ${fechaCorta(evento.ocurridoEn)}. Ver detalle`;
}

/**
 * La sección pide los últimos eventos con `orden=desc` y los muestra en orden cronológico, el más reciente abajo
 * (HU-28.1, pasos 2 y 6; design D3). S6 ya invierte el orden total, así que basta con invertir la respuesta.
 */
export function ordenCronologico<T>(eventosDescendentes: readonly T[]): T[] {
  return [...eventosDescendentes].reverse();
}

export interface FilaEstadoEvento {
  /** «Estado del pago» en los desembolsos (S4 manda ahí el estado del pago) y «Estado de la beca» en el resto. */
  etiqueta: string;
  nuevo: { texto: string; tono: TonoEstado };
  /** Solo lo recibe el coordinador. */
  anterior: { texto: string; tono: TonoEstado } | null;
}

function estadoVisible(estado: string, esPago: boolean): { texto: string; tono: TonoEstado } {
  return { texto: etiquetaEstadoBeca(estado), tono: esPago ? "neutro" : tonoEstadoBeca(estado) };
}

/** Fila del cambio de estado del detalle (design D5), o null si S6 no envió `estadoNuevo`. */
export function filaEstado(
  evento: Pick<EventoLineaTiempoDto, "categoria" | "estadoNuevo" | "estadoAnterior">
): FilaEstadoEvento | null {
  if (!evento.estadoNuevo) {
    return null;
  }
  const esPago = evento.categoria === "DESEMBOLSO";
  return {
    etiqueta: esPago ? "Estado del pago" : "Estado de la beca",
    nuevo: estadoVisible(evento.estadoNuevo, esPago),
    anterior: evento.estadoAnterior ? estadoVisible(evento.estadoAnterior, esPago) : null,
  };
}

/** «Motivo» en la suspensión y en el paso a Inactiva; «Justificación» en el resto (design D5). */
export function tituloJustificacion(evento: Pick<EventoLineaTiempoDto, "tipo">): string {
  return ["SUSPENSION", "INACTIVACION"].includes(evento.tipo.toUpperCase()) ? "Motivo" : "Justificación";
}

const ROLES: Record<string, string> = {
  SISTEMA: "Sistema",
  COORDINADOR: "Coordinación del programa",
  DIRECCION: "Dirección",
  FINANZAS: "Finanzas",
  BECARIO: "Becario",
  POSTULANTE: "Postulante",
  ENLACE_UNIVERSIDAD: "Enlace de universidad",
  COMITE_EVALUADOR: "Comité evaluador",
  API_UNIVERSIDAD: "Sistema de la universidad",
};

/** «Registrado por»: el rol con nombre legible, «Sistema» si fue automático; un rol desconocido, tal cual. */
export function textoActor(actorRol: string): string {
  const clave = actorRol
    .trim()
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toUpperCase();
  return ROLES[clave] ?? actorRol;
}
