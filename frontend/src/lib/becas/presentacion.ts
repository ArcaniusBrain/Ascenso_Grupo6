import { formatearMoneda } from "@/lib/formato";
import type { TonoEstado } from "@/components/ui/Estado";
import type { TonoFranja } from "@/components/layout/FranjaEstado";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";

/** Tono del estado de la beca: el color sube con el avance y ámbar o rojo solo para avisos (Figma, Fundamentos). */
export function tonoEstadoBeca(estado: string): TonoEstado {
  switch (estado.trim().toUpperCase()) {
    case "ACTIVA":
      return "exito";
    case "RENOVADA":
      return "acento";
    case "OTORGADA":
      return "info";
    case "SUSPENDIDA":
      return "alerta";
    case "REVOCADA":
      return "peligro";
    default:
      return "neutro";
  }
}

/**
 * Color de la franja de una beca (Figma 09, 19 y 21): verde cuando está lograda, turquesa mientras se otorga y azul en
 * los demás casos (suspendida, revocada…), porque el ámbar no tiene un tono oscuro legible con texto blanco. Lo usan
 * «Mi beca» y todas las páginas que cuelgan de una beca (línea de tiempo, detalle de evento…).
 */
export function tonoFranjaBeca(estado: string): TonoFranja {
  const e = estado.trim().toUpperCase();
  if (e === "ACTIVA" || e === "RENOVADA" || e === "CONCLUIDA") {
    return "logrado";
  }
  return e === "OTORGADA" ? "proceso" : "inicio";
}

/** «Activa», «Suspendida»: el estado como lo escribe la HU, con mayúscula inicial. */
export function etiquetaEstadoBeca(estado: string): string {
  const limpio = estado.trim().toLowerCase();
  return limpio.charAt(0).toUpperCase() + limpio.slice(1);
}

/**
 * Periodo a mostrar: el actual si la beca lo cubre (Figma 09: «periodo 2026-2»). Si no se conoce el periodo actual
 * (S2 no da el calendario al becario) o la beca no lo cubre, el rango de la beca: S4 no sabe cuál está en curso.
 */
export function textoPeriodo(beca: Pick<ResumenBecaDto, "codigoPeriodo" | "periodos">, periodoActual: string | null): string {
  const periodos = beca.periodos && beca.periodos.length > 0 ? beca.periodos : [beca.codigoPeriodo];
  if (periodoActual && periodos.includes(periodoActual)) {
    return `periodo ${periodoActual}`;
  }
  return periodos.length > 1 ? `periodos ${periodos[0]} a ${periodos[periodos.length - 1]}` : `periodo ${periodos[0]}`;
}

/** Frase de la franja de «Mi beca» (Figma 09): «Becas Ingeniería, periodo 2026-2. Recibiste $ 1.500 de $ 2.000.» */
export function fraseResumen(beca: ResumenBecaDto, esTitular: boolean, periodoActual: string | null = null): string {
  const programa = beca.nombrePrograma ?? "Programa sin nombre registrado";
  const verbo = esTitular ? "Recibiste" : "Recibió";
  return `${programa}, ${textoPeriodo(beca, periodoActual)}. ${verbo} ${formatearMoneda(beca.montoRecibido, beca.moneda)} de ${formatearMoneda(beca.montoAprobado, beca.moneda)}.`;
}

export type CriterioListaBecas =
  | { tipo: "cedula"; cedula: string }
  | { tipo: "programa"; programaId: string }
  | { tipo: "elegirPrograma" }
  | { tipo: "redirigir"; ruta: string }
  | { tipo: "sinAcceso"; mensaje: string };

export const SIN_PROGRAMAS = "No tienes programas asignados. Pide a Dirección que te asigne los programas que coordinas.";
export const SIN_ACCESO_BECAS = "Tu rol no tiene becas que consultar.";
export const SIN_CEDULA = "Tu cuenta no tiene una cédula registrada. Comunícate con la Fundación para completarla.";

/**
 * Qué lista de becas ve cada rol (HU-18.1; design §5): el becario las suyas por su cédula, el coordinador las de un
 * programa asignado, Dirección las del programa que elija y Finanzas va a su bandeja de desembolsos.
 */
export function criterioListaBecas(
  roles: readonly string[],
  sesion: { cedula?: string | null; programasAsignados?: readonly string[] },
  programaElegido?: string | null
): CriterioListaBecas {
  const tiene = (rol: string) => roles.some((r) => r.trim().toUpperCase() === rol);

  if (tiene("BECARIO")) {
    return sesion.cedula ? { tipo: "cedula", cedula: sesion.cedula } : { tipo: "sinAcceso", mensaje: SIN_CEDULA };
  }
  // S4 solo da el historial por cédula al BECARIO. El postulante entra por sus ofertas; si ya aceptó, «Ver mis becas»
  // lo lleva a /becas/[id], que sí lo admite como titular (design §14).
  if (tiene("POSTULANTE")) {
    return { tipo: "redirigir", ruta: "/ofertas" };
  }
  if (tiene("COORDINADOR")) {
    const asignados = sesion.programasAsignados ?? [];
    if (asignados.length === 0) {
      return { tipo: "sinAcceso", mensaje: SIN_PROGRAMAS };
    }
    const programa = programaElegido && asignados.includes(programaElegido) ? programaElegido : asignados[0];
    return { tipo: "programa", programaId: programa };
  }
  if (tiene("DIRECCION")) {
    return programaElegido ? { tipo: "programa", programaId: programaElegido } : { tipo: "elegirPrograma" };
  }
  if (tiene("FINANZAS")) {
    return { tipo: "redirigir", ruta: "/desembolsos" };
  }
  return { tipo: "sinAcceso", mensaje: SIN_ACCESO_BECAS };
}

/**
 * El historial de S4 trae una fila por periodo de cada beca (HU-18.1). La lista muestra una por beca: la del periodo
 * actual si la tiene y, si no, la primera que llega (la más reciente).
 */
export function unaFilaPorBeca<T extends { becaId: string; periodo: string }>(
  filas: readonly T[],
  periodoActual: string | null
): T[] {
  const porBeca = new Map<string, T>();
  for (const fila of filas) {
    const elegida = porBeca.get(fila.becaId);
    if (!elegida || (fila.periodo === periodoActual && elegida.periodo !== periodoActual)) {
      porBeca.set(fila.becaId, fila);
    }
  }
  return [...porBeca.values()];
}

/** Consulta del historial de S4 para el criterio, o null si no hay que consultar. */
export function consultaHistorial(criterio: CriterioListaBecas): string | null {
  if (criterio.tipo === "cedula") {
    return `?cedula=${encodeURIComponent(criterio.cedula)}`;
  }
  if (criterio.tipo === "programa") {
    return `?programaId=${encodeURIComponent(criterio.programaId)}`;
  }
  return null;
}
