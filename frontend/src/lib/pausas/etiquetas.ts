import type { TonoEstado } from "@/components/ui/Estado";

/** Motivos de la pausa en el orden de la HU-27.1 (sin opción por defecto en el formulario). */
export const MOTIVOS_PAUSA = [
  { valor: "LICENCIA_MEDICA", etiqueta: "Licencia médica" },
  { valor: "RETIRO_TEMPORAL", etiqueta: "Retiro temporal autorizado por la universidad" },
] as const;

export function etiquetaMotivoPausa(motivo: string): string {
  const codigo = motivo.trim().toUpperCase();
  return MOTIVOS_PAUSA.find((m) => m.valor === codigo)?.etiqueta ?? motivo;
}

const ESTADOS_SOLICITUD: Record<string, { texto: string; tono: TonoEstado }> = {
  PENDIENTE: { texto: "Pendiente", tono: "info" },
  APROBADA: { texto: "Aprobada", tono: "exito" },
  RECHAZADA: { texto: "Rechazada", tono: "neutro" },
};

export function etiquetaEstadoSolicitud(estado: string): string {
  return ESTADOS_SOLICITUD[estado.trim().toUpperCase()]?.texto ?? estado;
}

export function tonoEstadoSolicitud(estado: string): TonoEstado {
  return ESTADOS_SOLICITUD[estado.trim().toUpperCase()]?.tono ?? "neutro";
}

export function textoDuracion(meses: number): string {
  return meses === 1 ? "1 mes" : `${meses} meses`;
}

/** Textos de interfaz propuestos en el design D5 (los errores no se redactan aquí: son el `detail` de S4 y S5). */
export const TEXTOS_PAUSA = {
  soloBecaActiva: "Solo puedes pedir una pausa con una beca activa.",
  solicitudPendiente: "Tu solicitud de pausa quedó pendiente. La beca sigue activa hasta que el coordinador la apruebe.",
  decisionRegistrada: "La decisión quedó registrada.",
  becaActiva: "La beca quedó activa.",
  verificacionNoFavorable: "La verificación quedó registrada. La beca sigue suspendida.",
  sinPendientes: "No hay solicitudes de pausa pendientes.",
  sinBecasEnPausa: "No hay becas en pausa.",
  sinReportes: "No hay reportes académicos registrados para esta beca.",
} as const;

/** «La duración máxima de pausa de tu programa es de N meses.» (nota informativa; la regla la aplica S4). */
export function notaDuracionMaxima(meses: number | null | undefined): string | null {
  if (meses === null || meses === undefined || !Number.isFinite(meses)) {
    return null;
  }
  return `La duración máxima de pausa de tu programa es de ${textoDuracion(meses)}.`;
}
