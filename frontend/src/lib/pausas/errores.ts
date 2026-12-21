import { ErrorApiAscenso } from "@/lib/bff/client";
import type { ResultadoServidor } from "@/lib/bff/servidor";

/** Lo que una vista muestra de una consulta: los datos o el mensaje del sistema tal cual, nunca los dos. */
export interface DatosOMensaje<T> {
  datos: T | null;
  mensaje: string | null;
}

/** Un error (incluido un `403`) deja la vista sin datos y con el `detail` del servicio tal cual. */
export function datosOMensaje<T>(r: ResultadoServidor<T>): DatosOMensaje<T> {
  return r.ok ? { datos: r.datos, mensaje: null } : { datos: null, mensaje: r.mensaje };
}

/** El mensaje del sistema tal cual (el `detail` de S4 o S5); el genérico solo si el error no lo trae. */
export function mensajeDeError(error: unknown, generico: string): string {
  if (error instanceof ErrorApiAscenso || error instanceof Error) {
    return error.message || generico;
  }
  return generico;
}

/** Un `409` (concurrencia, solicitud ya resuelta, beca que cambió) pide recargar las listas. */
export function pideRecargar(error: unknown): boolean {
  return error instanceof ErrorApiAscenso && error.status === 409;
}
