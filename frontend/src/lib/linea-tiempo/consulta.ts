import type { OrdenLineaTiempo } from "@/lib/contratos/s6-linea-tiempo";

/** Eventos por página de la vista completa: el valor por defecto de S6 (design D7). */
export const TAMANO_PAGINA_COMPLETA = 50;

/** Eventos de la sección de «Mi beca» (Figma 09, nodo 26:771: cuatro filas). */
export const EVENTOS_SECCION = 4;

/** `?pagina=` de la dirección: un valor no numérico, decimal o menor que 1 se trata como 1 (design D6). */
export function leerPagina(valor: string | string[] | undefined): number {
  const texto = Array.isArray(valor) ? valor[0] : valor;
  if (!texto || !/^\d+$/.test(texto.trim())) {
    return 1;
  }
  const pagina = Number(texto.trim());
  return Number.isSafeInteger(pagina) && pagina >= 1 ? pagina : 1;
}

/** Ruta de S6 para la línea de tiempo de una beca, con su paginación y su orden. */
export function armarRutaLineaTiempo(
  becaId: string,
  opciones: { pagina?: number; tamanoPagina?: number; orden?: OrdenLineaTiempo } = {}
): string {
  const parametros = new URLSearchParams();
  if (opciones.pagina !== undefined) {
    parametros.set("pagina", String(opciones.pagina));
  }
  if (opciones.tamanoPagina !== undefined) {
    parametros.set("tamanoPagina", String(opciones.tamanoPagina));
  }
  if (opciones.orden !== undefined) {
    parametros.set("orden", opciones.orden);
  }
  const consulta = parametros.toString();
  return `/api/v1/lineas-tiempo/becas/${encodeURIComponent(becaId)}${consulta ? `?${consulta}` : ""}`;
}

/** Ruta de S6 para el detalle de un evento. */
export function armarRutaEvento(becaId: string, eventoId: string): string {
  return `/api/v1/lineas-tiempo/becas/${encodeURIComponent(becaId)}/eventos/${encodeURIComponent(eventoId)}`;
}

/** Dirección de la vista completa en la plataforma; la primera página no lleva `?pagina=`. */
export function hrefLineaTiempo(becaId: string, pagina = 1): string {
  const base = `/becas/${encodeURIComponent(becaId)}/linea-tiempo`;
  return pagina > 1 ? `${base}?pagina=${pagina}` : base;
}

/** Dirección del detalle de un evento; conserva la página de la que se viene para el enlace de regreso. */
export function hrefEvento(becaId: string, eventoId: string, pagina = 1): string {
  const base = `/becas/${encodeURIComponent(becaId)}/linea-tiempo/${encodeURIComponent(eventoId)}`;
  return pagina > 1 ? `${base}?pagina=${pagina}` : base;
}
