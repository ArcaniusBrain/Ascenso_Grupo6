import { formatearMoneda } from "@/lib/formato";
import type { TonoEstado } from "@/components/ui/Estado";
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

/** «Activa», «Suspendida»: el estado como lo escribe la HU, con mayúscula inicial. */
export function etiquetaEstadoBeca(estado: string): string {
  const limpio = estado.trim().toLowerCase();
  return limpio.charAt(0).toUpperCase() + limpio.slice(1);
}

/** Frase de la franja de «Mi beca» (Figma 09): «Becas Ingeniería, periodo 2026-2. Recibiste $ 1.500 de $ 2.000.» */
export function fraseResumen(beca: ResumenBecaDto, esTitular: boolean): string {
  const programa = beca.nombrePrograma ?? "Programa sin nombre registrado";
  const verbo = esTitular ? "Recibiste" : "Recibió";
  return `${programa}, periodo ${beca.codigoPeriodo}. ${verbo} ${formatearMoneda(beca.montoRecibido, beca.moneda)} de ${formatearMoneda(beca.montoAprobado, beca.moneda)}.`;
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

  if (tiene("BECARIO") || tiene("POSTULANTE")) {
    return sesion.cedula ? { tipo: "cedula", cedula: sesion.cedula } : { tipo: "sinAcceso", mensaje: SIN_CEDULA };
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
