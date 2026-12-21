import { ErrorApiAscenso } from "@/lib/bff/client";

/** Lo que la interfaz necesita de un `application/problem+json` de S4 o S1: el `detail` tal cual y la extensión `code`. */
export interface ProblemaLeido {
  status: number;
  code: string | null;
  /** Mensaje del sistema tal cual; null si la respuesta no lo trae. */
  detail: string | null;
}

/** Lee `detail` y `code` del cuerpo de una respuesta de error (texto JSON o vacío). */
export function leerProblema(status: number, cuerpo: string | null | undefined): ProblemaLeido {
  if (!cuerpo) {
    return { status, code: null, detail: null };
  }
  try {
    const p = JSON.parse(cuerpo) as { detail?: unknown; code?: unknown };
    return {
      status,
      code: typeof p.code === "string" && p.code ? p.code : null,
      detail: typeof p.detail === "string" && p.detail ? p.detail : null,
    };
  } catch {
    return { status, code: null, detail: null };
  }
}

/** Convierte el error que lanza `llamarApiBff` (u otro) en un problema leído. Sin respuesta, status 0. */
export function problemaDeError(error: unknown): ProblemaLeido {
  if (error instanceof ErrorApiAscenso) {
    return {
      status: error.status,
      code: error.code && error.code !== "ERROR_API" ? error.code : null,
      detail: error.message || null,
    };
  }
  return { status: 0, code: null, detail: error instanceof Error && error.message ? error.message : null };
}

export const MENSAJE_GENERICO = "No se pudo completar la operación. Intenta de nuevo.";

/** El mensaje del sistema tal cual o, si no viene, el texto de respaldo. */
export function mensajeDe(problema: ProblemaLeido, respaldo: string = MENSAJE_GENERICO): string {
  return problema.detail ?? respaldo;
}

/** Un `401` o `403` no muestra datos de la beca: solo el mensaje del sistema (HU-21.1 FA-7, HU-22.1 FA-6). */
export function muestraDatos(status: number): boolean {
  return status !== 401 && status !== 403;
}
