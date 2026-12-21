import type { BecaHistorialItemDto } from "@/lib/contratos/s4-becas";

/**
 * Búsqueda del historial de becas (HU-18.1; design «Coordinador y Dirección — Historial de becas»): un solo criterio a
 * la vez, guardado en la URL; S4 decide el acceso y devuelve los mensajes literales.
 */

export type ModoBusqueda = "cedula" | "programa" | "periodo";

export const MODOS_BUSQUEDA: { id: ModoBusqueda; etiqueta: string }[] = [
  { id: "cedula", etiqueta: "Cédula" },
  { id: "programa", etiqueta: "Programa" },
  { id: "periodo", etiqueta: "Periodo" },
];

export interface CriterioHistorial {
  modo: ModoBusqueda;
  valor: string;
}

/**
 * Ruta de la página (design D9): propia y no bajo `/becas`, para que la barra marque solo «Historial» (`esSeccionActiva`
 * compara prefijos) y para no convivir con `/becas/[id]`.
 */
export const RUTA_HISTORIAL = "/historial-becas";

const ROLES_HISTORIAL = ["COORDINADOR", "DIRECCION"];

/** Solo coordinación y Dirección usan la búsqueda (HU-18.1 Escenarios 8, 9 y 12). */
export function puedeUsarHistorial(roles: readonly string[]): boolean {
  return roles.some((r) => ROLES_HISTORIAL.includes(r.trim().toUpperCase()));
}

/** Texto de interfaz para quien abre la dirección sin permiso. */
export const HISTORIAL_SIN_ACCESO = "No tienes permiso para consultar el historial de becas.";

/** El criterio de la URL (`?cedula=`, `?programaId=` o `?periodo=`); con varios, manda el primero en ese orden. */
export function criterioDesdeParams(params: { cedula?: string; programaId?: string; periodo?: string }): CriterioHistorial | null {
  const cedula = params.cedula?.trim();
  if (cedula) {
    return { modo: "cedula", valor: cedula };
  }
  const programa = params.programaId?.trim();
  if (programa) {
    return { modo: "programa", valor: programa };
  }
  const periodo = params.periodo?.trim();
  return periodo ? { modo: "periodo", valor: periodo } : null;
}

const PARAMETRO: Record<ModoBusqueda, string> = { cedula: "cedula", programa: "programaId", periodo: "periodo" };

/** Consulta para S4 y para la URL de la página: siempre un solo parámetro. */
export function consultaCriterio(criterio: CriterioHistorial): string {
  return `?${PARAMETRO[criterio.modo]}=${encodeURIComponent(criterio.valor.trim())}`;
}

/** «Quitar filtro» (HU-18.1 flujo paso 7): vuelve a la búsqueda por cédula, sin resultados. */
export function quitarFiltro(): { modo: ModoBusqueda; valor: string; ruta: string } {
  return { modo: "cedula", valor: "", ruta: RUTA_HISTORIAL };
}

/** Columnas por modo: por cédula, los datos de cada beca; por programa o periodo, también la persona. */
export function columnasPorModo(modo: ModoBusqueda): string[] {
  return modo === "cedula"
    ? ["programa", "periodo", "monto", "marca", "estado", "activa"]
    : ["persona", "programa", "periodo", "estado"];
}

/** Marca del programa: «Completo» o «Parcial». */
export function marcaAlcance(alcance: string): string {
  return alcance.trim().toUpperCase() === "COMPLETO" ? "Completo" : "Parcial";
}

/**
 * Abrir la beca desde el historial (HU-18.1 flujo paso 4): Dirección siempre; la coordinación solo las de sus
 * programas (S4 no le abre otras).
 */
export function puedeAbrirBeca(
  fila: Pick<BecaHistorialItemDto, "programaId">,
  usuario: { roles: readonly string[]; programasAsignados?: readonly string[] }
): boolean {
  const roles = usuario.roles.map((r) => r.trim().toUpperCase());
  if (roles.includes("DIRECCION")) {
    return true;
  }
  return roles.includes("COORDINADOR") && (usuario.programasAsignados ?? []).includes(fila.programaId);
}

/** Encabezado de la búsqueda por cédula: nombre y cédula de la persona. */
export function encabezadoPersona(items: readonly Pick<BecaHistorialItemDto, "nombrePostulante" | "cedulaPostulante">[]): string | null {
  const primera = items[0];
  return primera ? `${primera.nombrePostulante} · ${primera.cedulaPostulante}` : null;
}

/**
 * Mensaje a mostrar sin filas: el `mensaje` de una respuesta 200 vacía o el `detail` de un 400/403/404, tal cual
 * (HU-18.1 Escenarios 2, 3, 6 y 11). Null si hay filas.
 */
export function mensajeSinResultados(
  resultado:
    | { ok: true; datos: { items: readonly unknown[]; mensaje?: string | null } }
    | { ok: false; mensaje: string }
): { texto: string; tono: "info" | "peligro" } | null {
  if (!resultado.ok) {
    return { texto: resultado.mensaje, tono: "peligro" };
  }
  if (resultado.datos.items.length > 0) {
    return null;
  }
  return { texto: resultado.datos.mensaje ?? "No hay becas para esta búsqueda.", tono: "info" };
}
