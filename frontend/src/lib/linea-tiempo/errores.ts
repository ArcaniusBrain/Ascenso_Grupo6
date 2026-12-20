/** Mensaje genérico de lectura de S6 (`LECTURA_NO_DISPONIBLE`): también para un error de red o sin `detail`. */
export const MENSAJE_LECTURA_NO_DISPONIBLE = "La información no está disponible en este momento. Intenta más tarde.";

/** Lo que el BFF devuelve de una llamada a S6 (`RespuestaBackendBff`). */
export interface RespuestaCruda {
  status: number;
  ok: boolean;
  bodyText: string;
}

export type ResultadoLineaTiempo<T> =
  | { tipo: "ok"; datos: T }
  | { tipo: "login" }
  /** Ningún evento: solo el mensaje del sistema tal cual (Escenarios 6 y 8). */
  | { tipo: "aviso"; mensaje: string; tono: "info" | "alerta" };

/**
 * Códigos del BFF que significan que S6 no llegó a responder (sin red o sin servicio configurado): se muestra el
 * mensaje de lectura de S6 en lugar de un texto técnico.
 */
const CODIGOS_SIN_RESPUESTA = new Set(["BACKEND_NO_DISPONIBLE", "SERVICIO_NO_CONFIGURADO", "SERVICIO_NO_ENCONTRADO"]);

/**
 * Interpreta la respuesta de S6 para la línea de tiempo (design D6): `401` lleva a iniciar sesión; `400`, `403`, `404`
 * y `503` muestran el `detail` del sistema tal cual y ningún evento; un error de red o una respuesta sin `detail`
 * muestran el mensaje genérico de lectura de S6.
 */
export function interpretarRespuestaLineaTiempo<T>(respuesta: RespuestaCruda): ResultadoLineaTiempo<T> {
  if (respuesta.status === 401) {
    return { tipo: "login" };
  }
  if (respuesta.ok) {
    try {
      return { tipo: "ok", datos: JSON.parse(respuesta.bodyText) as T };
    } catch {
      return { tipo: "aviso", mensaje: MENSAJE_LECTURA_NO_DISPONIBLE, tono: "info" };
    }
  }

  let mensaje = MENSAJE_LECTURA_NO_DISPONIBLE;
  try {
    const problema = JSON.parse(respuesta.bodyText) as { detail?: unknown; code?: unknown };
    const sinRespuesta = typeof problema.code === "string" && CODIGOS_SIN_RESPUESTA.has(problema.code);
    if (!sinRespuesta && typeof problema.detail === "string" && problema.detail.trim() !== "") {
      mensaje = problema.detail;
    }
  } catch {
    // Sin cuerpo legible: queda el mensaje genérico de lectura.
  }
  return { tipo: "aviso", mensaje, tono: respuesta.status === 403 ? "alerta" : "info" };
}
