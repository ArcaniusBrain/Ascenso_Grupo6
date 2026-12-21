export interface Paginacion {
  pagina: number;
  totalPaginas: number;
  /** «Página 2 de 3». */
  texto: string;
  /** «120 eventos». */
  textoTotal: string;
  anterior: string | null;
  siguiente: string | null;
}

/**
 * Control de páginas de la vista completa (design D7): «Anterior», «Siguiente» y «Página X de Y». Con una sola página
 * (o ninguna) no hay control y devuelve null.
 */
export function armarPaginacion(
  total: number,
  pagina: number,
  tamanoPagina: number,
  href: (pagina: number) => string
): Paginacion | null {
  const totalPaginas = tamanoPagina > 0 ? Math.ceil(Math.max(total, 0) / tamanoPagina) : 0;
  if (totalPaginas <= 1) {
    return null;
  }
  return {
    pagina,
    totalPaginas,
    texto: `Página ${pagina} de ${totalPaginas}`,
    textoTotal: textoCantidadEventos(total),
    anterior: pagina > 1 ? href(Math.min(pagina - 1, totalPaginas)) : null,
    siguiente: pagina < totalPaginas ? href(pagina + 1) : null,
  };
}

/** «1 evento», «7 eventos». */
export function textoCantidadEventos(total: number): string {
  return total === 1 ? "1 evento" : `${total} eventos`;
}
