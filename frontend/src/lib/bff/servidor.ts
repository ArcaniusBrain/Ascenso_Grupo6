import { llamarBackendDesdeBff } from "@/lib/bff/proxy";

export type ResultadoServidor<T> =
  | { ok: true; datos: T }
  | { ok: false; status: number; mensaje: string };

/**
 * GET desde un Server Component: devuelve los datos o el detalle del error del servicio tal cual (para mostrarlo en
 * un aviso), con un texto genérico si el servicio no lo da.
 */
export async function obtenerDelServicio<T>(ruta: string, mensajeGenerico: string): Promise<ResultadoServidor<T>> {
  const resp = await llamarBackendDesdeBff({ ruta });
  if (resp.ok && resp.bodyText) {
    try {
      return { ok: true, datos: JSON.parse(resp.bodyText) as T };
    } catch {
      return { ok: false, status: 502, mensaje: mensajeGenerico };
    }
  }
  let mensaje = mensajeGenerico;
  try {
    const problema = JSON.parse(resp.bodyText) as { detail?: string };
    mensaje = problema.detail ?? mensajeGenerico;
  } catch {
    // Sin cuerpo legible: se queda el texto genérico.
  }
  return { ok: false, status: resp.status, mensaje };
}
