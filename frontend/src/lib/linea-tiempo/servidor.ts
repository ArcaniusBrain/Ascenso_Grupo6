import { llamarBackendDesdeBff } from "@/lib/bff/proxy";
import { interpretarRespuestaLineaTiempo, type ResultadoLineaTiempo } from "@/lib/linea-tiempo/errores";

/** GET a S6 desde un Server Component, con la sesión de la cookie (ADR-28), ya interpretado (design D6). */
export async function consultarLineaTiempo<T>(ruta: string): Promise<ResultadoLineaTiempo<T>> {
  const [camino, consulta] = ruta.split("?", 2);
  const respuesta = await llamarBackendDesdeBff({ ruta: camino, queryString: consulta ?? "" });
  return interpretarRespuestaLineaTiempo<T>(respuesta);
}
