/** Pestañas de «Mi beca», en el orden de Figma 09 (nodo 26:646). */
export const PESTANAS_BECA = [
  { id: "mi-beca", etiqueta: "Mi beca" },
  { id: "desembolsos", etiqueta: "Desembolsos" },
  { id: "reporte-academico", etiqueta: "Reporte académico" },
  { id: "renovacion", etiqueta: "Renovación" },
  { id: "datos-pago", etiqueta: "Datos de pago" },
  { id: "consultas", etiqueta: "Consultas" },
] as const;

export type IdPestana = (typeof PESTANAS_BECA)[number]["id"];

/** Lo mínimo que la lógica necesita de una entrada de `secciones.tsx`. */
export interface EntradaConAlcance {
  id: string;
  pestana: IdPestana;
  orden: number;
  /** Roles que ven la entrada; vacío = nadie. */
  roles: readonly string[];
}

function normalizar(roles: readonly string[]): Set<string> {
  return new Set(roles.map((r) => r.trim().toUpperCase()));
}

const POSICION_PESTANA = new Map<string, number>(PESTANAS_BECA.map((p, i) => [p.id, i]));

/** Entradas que puede ver la persona, por pestaña (orden de Figma) y luego por su orden. */
export function entradasVisibles<T extends EntradaConAlcance>(entradas: readonly T[], roles: readonly string[]): T[] {
  const propios = normalizar(roles);
  return entradas
    .filter((e) => e.roles.some((r) => propios.has(r.toUpperCase())))
    .sort((a, b) => (POSICION_PESTANA.get(a.pestana) ?? 0) - (POSICION_PESTANA.get(b.pestana) ?? 0) || a.orden - b.orden);
}

/** Entrada de la barra superior (misma forma que `EntradaBarra` de `BarraNavegacion`). */
export interface EntradaBarraBeca {
  id: string;
  etiqueta: string;
  href: string;
  activo: boolean;
}

/**
 * Barra del titular dentro de su beca (Figma 09 y 29): las pestañas visibles de la beca en lugar de las secciones de su
 * rol. Recibe las entradas para no importar `secciones.tsx` (JSX) desde aquí.
 */
export function navegacionTitular(
  becaId: string,
  entradas: readonly EntradaConAlcance[],
  roles: readonly string[],
  activa: IdPestana | null
): EntradaBarraBeca[] {
  return pestanasVisibles(entradasVisibles(entradas, roles)).map((p) => ({
    id: p.id,
    etiqueta: p.etiqueta,
    href: `/becas/${becaId}?pestana=${p.id}`,
    activo: p.id === activa,
  }));
}

/** Pestañas que tienen al menos una sección visible. */
export function pestanasVisibles(entradas: readonly EntradaConAlcance[]): (typeof PESTANAS_BECA)[number][] {
  const usadas = new Set(entradas.map((e) => e.pestana));
  return PESTANAS_BECA.filter((p) => usadas.has(p.id));
}

/** La pestaña pedida en `?pestana=` si es visible; si no, la primera visible. */
export function pestanaActiva(pedida: string | undefined, visibles: readonly { id: IdPestana }[]): IdPestana | null {
  if (visibles.length === 0) {
    return null;
  }
  return visibles.find((p) => p.id === pedida)?.id ?? visibles[0].id;
}

/**
 * El único aviso de «Mi beca» (Figma 22:61: lleva la única acción primaria de la vista): el primero, por orden, que
 * tenga contenido.
 */
export function primerAviso<T>(avisos: readonly (T | null | undefined)[]): T | null {
  return avisos.find((a) => a !== null && a !== undefined) ?? null;
}
