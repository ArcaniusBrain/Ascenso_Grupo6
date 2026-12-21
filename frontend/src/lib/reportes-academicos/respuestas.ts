import { ErrorApiAscenso } from "@/lib/bff/client";

/** Lo mínimo de una respuesta fallida: el estado HTTP y el `detail` del servicio tal cual. */
export interface FalloServicio {
  status: number;
  mensaje: string;
}

/**
 * Qué hace la vista con un error de S5 (design D7):
 * - `401`: vuelve a iniciar sesión;
 * - `403` y `404`: muestra el mensaje del sistema sin ningún dato (HU-24.1 E4, HU-24.2 E3, enlace sin universidad);
 * - `409` y `422`: muestra el mensaje en el formulario y conserva lo escrito;
 * - otro: muestra el mensaje como error general.
 */
export type ReaccionError =
  | { tipo: "iniciarSesion" }
  | { tipo: "sinDatos"; mensaje: string }
  | { tipo: "formulario"; mensaje: string }
  | { tipo: "general"; mensaje: string };

export function reaccionarAError(fallo: FalloServicio): ReaccionError {
  if (fallo.status === 401) {
    return { tipo: "iniciarSesion" };
  }
  if (fallo.status === 403 || fallo.status === 404) {
    return { tipo: "sinDatos", mensaje: fallo.mensaje };
  }
  if (fallo.status === 409 || fallo.status === 422) {
    return { tipo: "formulario", mensaje: fallo.mensaje };
  }
  return { tipo: "general", mensaje: fallo.mensaje };
}

/** Convierte lo que lanza `llamarApiBff` en un `FalloServicio`. */
export function falloDesdeError(error: unknown, mensajeGenerico: string): FalloServicio {
  if (error instanceof ErrorApiAscenso) {
    return { status: error.status, mensaje: error.message || mensajeGenerico };
  }
  return { status: 0, mensaje: mensajeGenerico };
}
