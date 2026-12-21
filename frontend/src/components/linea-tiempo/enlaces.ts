/**
 * Enlaces de navegación con el aspecto de `Boton` (mismas clases base y de variante, sin los estados `disabled`, que un
 * enlace no tiene). `Boton` no exporta sus clases y este bloque no cambia la base; si la base llega a exportarlas,
 * estas constantes se reemplazan por ellas.
 */
const BASE_BOTON =
  "ascenso-focus inline-flex h-11 cursor-pointer items-center justify-center gap-2 px-4 text-cuerpo font-semibold leading-[1.25rem] transition-colors";

/** Botón terciario como enlace («Ver todo», «Volver a la beca»; Figma 26:794 y 78:3649): nunca es la acción primaria. */
export const CLASES_ENLACE_TERCIARIO = `${BASE_BOTON} rounded-[var(--radius-md)] bg-transparent text-[var(--color-text-brand)] hover:bg-[var(--color-bg-brand-soft)]`;

/** Botón secundario como enlace (paginación de la vista completa, Figma 78:3921). */
export const CLASES_ENLACE_SECUNDARIO = `${BASE_BOTON} rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] text-[var(--color-text-primary)] hover:bg-[var(--color-bg-subtle)]`;
