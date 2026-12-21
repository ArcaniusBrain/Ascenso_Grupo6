/**
 * Lectura de la respuesta de un servicio y su reenvío al navegador sin alterar los bytes
 * (`mostrar-estado-financiero-auditoria`, design D7, hueco H1).
 *
 * `Response.text()` decodifica y quita la marca UTF-8 (`EF BB BF`) con la que S6 entrega el CSV, y el BFF solo
 * reenviaba `Content-Type`: el archivo perdía su nombre y Excel mostraba mal las tildes. Aquí se guardan los bytes tal
 * cual para el navegador y, aparte, el texto decodificado para quienes leen JSON desde el servidor.
 */

export interface RespuestaBackendBff {
  status: number;
  ok: boolean;
  contentType: string;
  /** Texto decodificado en UTF-8 (sin la marca de codificación), para leer JSON desde el servidor. */
  bodyText: string;
  /** Bytes exactos del servicio; se reenvían tal cual al navegador. */
  bodyBytes?: ArrayBuffer;
  /** Nombre del archivo que propone el servicio (`attachment; filename=...`). */
  contentDisposition?: string;
}

const TIPO_POR_DEFECTO = "application/json; charset=utf-8";

export async function leerRespuestaBackend(response: Response): Promise<RespuestaBackendBff> {
  const bodyBytes = await response.arrayBuffer();
  // `TextDecoder` quita la marca UTF-8 igual que `Response.text()`: el JSON se sigue leyendo igual que antes.
  const bodyText = new TextDecoder("utf-8").decode(bodyBytes);
  const contentDisposition = response.headers.get("content-disposition");

  return {
    status: response.status,
    ok: response.ok,
    contentType: response.headers.get("content-type") ?? TIPO_POR_DEFECTO,
    bodyText,
    bodyBytes,
    ...(contentDisposition ? { contentDisposition } : {}),
  };
}

/**
 * Respuesta para el navegador con una lista blanca de cabeceras (`Content-Type`, `Content-Disposition` y
 * `Cache-Control: no-store`). Nunca se reenvían `Set-Cookie` ni otras cabeceras del servicio.
 */
export function respuestaParaNavegador(resp: RespuestaBackendBff): Response {
  const headers = new Headers({
    "Content-Type": resp.contentType,
    "Cache-Control": "no-store",
  });
  if (resp.contentDisposition) {
    headers.set("Content-Disposition", resp.contentDisposition);
  }

  // 204, 205 y 304 no admiten cuerpo: `new Response` fallaría.
  const sinCuerpo = resp.status === 204 || resp.status === 205 || resp.status === 304;
  return new Response(sinCuerpo ? null : (resp.bodyBytes ?? resp.bodyText), { status: resp.status, headers });
}
