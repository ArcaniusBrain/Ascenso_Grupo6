import type { VentanaRenovacionDto } from "@/lib/contratos/s4-renovacion";

/** Mensaje si la llamada no llega al BFF (propuesto, design §6). */
export const SIN_CONEXION = "No se pudo conectar con la plataforma. Revisa tu conexión e intenta de nuevo.";

/** Error de una operación de renovación, con el `detail` del servicio tal cual (design §5 y §6). */
export interface ProblemaRenovacion {
  /** 0 si la llamada no llegó (red). */
  status: number;
  mensaje: string;
  codigo: string | null;
  /** `409 VENTANA_YA_DEFINIDA` trae la ventana existente (HU-26.1 FA-2, E10). */
  ventanaExistente: VentanaRenovacionDto | null;
  /** Un 403 o 404 reemplaza el contenido por el mensaje, sin datos. */
  sinDatos: boolean;
}

export type ResultadoOperacion<T> = { ok: true; datos: T } | { ok: false; problema: ProblemaRenovacion };

/** Lee un `ProblemDetails` de S4 o S2; si no hay `detail`, usa el texto genérico de la acción. */
export function interpretarProblema(status: number, cuerpo: string, mensajeGenerico: string): ProblemaRenovacion {
  let problema: { detail?: unknown; code?: unknown; ventanaExistente?: unknown } = {};
  try {
    const leido: unknown = cuerpo ? JSON.parse(cuerpo) : {};
    if (leido && typeof leido === "object") {
      problema = leido as typeof problema;
    }
  } catch {
    // Sin cuerpo legible: se queda el texto genérico.
  }
  const ventana = problema.ventanaExistente;
  return {
    status,
    mensaje: typeof problema.detail === "string" && problema.detail.trim() ? problema.detail : mensajeGenerico,
    codigo: typeof problema.code === "string" ? problema.code : null,
    ventanaExistente:
      ventana && typeof ventana === "object" && "ventanaId" in ventana ? (ventana as VentanaRenovacionDto) : null,
    sinDatos: status === 403 || status === 404,
  };
}

/**
 * El mismo `operationId` se reutiliza tras un fallo de red o del servicio (5xx, por ejemplo el `503` de la reserva en
 * S2), para que S4 deduplique el reintento. Tras un éxito o una regla incumplida (4xx) el siguiente intento es nuevo.
 */
export function debeReutilizarOperacion(status: number): boolean {
  return status === 0 || status >= 500;
}

/** `operationId` del siguiente intento (design §5). */
export function siguienteOperacionId(
  actual: string,
  resultado: { ok: true } | { ok: false; problema: Pick<ProblemaRenovacion, "status"> },
  generar: () => string = () => crypto.randomUUID()
): string {
  return !resultado.ok && debeReutilizarOperacion(resultado.problema.status) ? actual : generar();
}

/**
 * Llamada del navegador al BFF (`/api/bff/api/v1/...`) que conserva el `ProblemDetails` completo. `llamarApiBff` de la
 * base lo reduce a un mensaje y aquí hace falta `ventanaExistente` (HU-26.1 E10).
 */
export async function ejecutarOperacion<T>(
  ruta: string,
  opciones: { metodo?: "GET" | "POST"; cuerpo?: unknown; mensajeGenerico: string },
  fetchImpl: typeof fetch = fetch
): Promise<ResultadoOperacion<T>> {
  let respuesta: Response;
  try {
    respuesta = await fetchImpl(`/api/bff${ruta}`, {
      method: opciones.metodo ?? (opciones.cuerpo === undefined ? "GET" : "POST"),
      headers: opciones.cuerpo === undefined ? undefined : { "Content-Type": "application/json; charset=utf-8" },
      body: opciones.cuerpo === undefined ? undefined : JSON.stringify(opciones.cuerpo),
      credentials: "same-origin",
    });
  } catch {
    return {
      ok: false,
      problema: { status: 0, mensaje: SIN_CONEXION, codigo: null, ventanaExistente: null, sinDatos: false },
    };
  }
  const texto = await respuesta.text();
  if (!respuesta.ok) {
    return { ok: false, problema: interpretarProblema(respuesta.status, texto, opciones.mensajeGenerico) };
  }
  try {
    return { ok: true, datos: (texto ? JSON.parse(texto) : undefined) as T };
  } catch {
    return {
      ok: false,
      problema: { status: 502, mensaje: opciones.mensajeGenerico, codigo: null, ventanaExistente: null, sinDatos: false },
    };
  }
}
