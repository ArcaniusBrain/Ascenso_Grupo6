import type { SuspensionRequest, SuspensionVigenteResponse } from "@/lib/contratos/s4-gestion-estado";
import { formatearFechaCorta } from "@/lib/formato";

/** Lo que escribe el coordinador en la ventana «Suspender beca» (HU-21.1). */
export interface FormularioSuspension {
  motivo: string;
  accionRequerida: string;
  /** `AAAA-MM-DD` del `CampoFecha`, o vacío. */
  fechaRevision: string;
  indefinida: boolean;
}

export const FORMULARIO_SUSPENSION_VACIO: FormularioSuspension = {
  motivo: "",
  accionRequerida: "",
  fechaRevision: "",
  indefinida: false,
};

/**
 * Cuerpo de `POST /suspender`, tal cual lo escrito: S4 valida y responde con el mensaje literal de la HU. Si la
 * suspensión es indefinida la fecha va nula, así nunca se envían las dos (HU-21.1).
 */
export function armarSolicitudSuspension(f: FormularioSuspension): SuspensionRequest {
  const fecha = f.fechaRevision.trim();
  return {
    motivo: f.motivo,
    accionRequerida: f.accionRequerida,
    fechaRevision: f.indefinida || fecha === "" ? null : fecha,
    indefinida: f.indefinida,
  };
}

export const TEXTO_INDEFINIDA_BECARIO = "Sin fecha de revisión: la suspensión se resolverá de forma manual.";
export const TEXTO_INDEFINIDA_COORDINADOR = "Indefinida: se resolverá de forma manual";

/**
 * Fecha de revisión para mostrar, o la frase de suspensión indefinida (HU-21.1 E5 y FA-4). La fecha va en el formato
 * único de la plataforma («15 nov 2026», `formatearFechaCorta`), que toma el día `AAAA-MM-DD` tal cual, sin zona horaria.
 */
export function textoRevision(
  suspension: Pick<SuspensionVigenteResponse, "fechaRevision" | "indefinida">,
  para: "becario" | "coordinador" = "becario"
): string {
  if (suspension.indefinida || !suspension.fechaRevision) {
    return para === "becario" ? TEXTO_INDEFINIDA_BECARIO : TEXTO_INDEFINIDA_COORDINADOR;
  }
  return formatearFechaCorta(suspension.fechaRevision);
}

export function becaSuspendida(estado: string): boolean {
  return estado.trim().toUpperCase() === "SUSPENDIDA";
}

/** «Tu suspensión» se pinta solo con la beca Suspendida y una suspensión de RF-21; la pausa es del bloque de RF-27. */
export function debeMostrarSuspensionBecario(
  estado: string,
  suspension: Pick<SuspensionVigenteResponse, "tipo"> | null | undefined
): boolean {
  return becaSuspendida(estado) && suspension?.tipo === "SUSPENSION";
}
