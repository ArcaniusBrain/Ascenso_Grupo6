/**
 * Utilidades de texto plano para consultas (HU-32.1 Escenario 5).
 * Conserva el contenido literal sin interpretar HTML ni scripts; la vista renderiza
 * siempre como nodo de texto React (nunca dangerouslySetInnerHTML).
 */

export function normalizarTextoPlano(valor: string): string {
  return valor.replace(/\r\n?/g, "\n").trim();
}

export function escaparHtmlParaTextoPlano(valor: string): string {
  return valor
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

export function contieneEtiquetasPotencialmentePeligrosas(valor: string): boolean {
  return /<\s*\/?\s*[a-z][^>]*>/i.test(valor);
}
