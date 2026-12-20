import type { AccionBecaDto } from "@/lib/contratos/s4-gestion-estado";

/** Acciones de RF-21 y RF-22 que gestiona este bloque; `ReactivarTrasPausa` es del bloque de pausas (RF-27). */
export type AccionGestion = "Suspender" | "Reanudar" | "Revocar";

export interface BotonAccionGestion {
  accion: AccionGestion;
  etiqueta: string;
  /** «Revocar» es irreversible: botón de peligro en rojo; las demás, secundario (design D3). */
  variante: "secundario" | "peligro";
}

export interface AccionesGestion {
  botones: BotonAccionGestion[];
  /** Motivos de S4, tal cual y sin repetir, de lo que no está disponible cuando corresponde mostrarlos. */
  notas: string[];
}

const ORDEN: readonly AccionGestion[] = ["Suspender", "Reanudar", "Revocar"];

function esAccionGestion(accion: string): accion is AccionGestion {
  return (ORDEN as readonly string[]).includes(accion);
}

/**
 * Botones y notas de la sección «Estado de la beca» del coordinador (design D3). S4 decide qué está disponible; aquí
 * solo se ordena y se elige qué motivos mostrar:
 * - sin ninguna acción disponible, los motivos de las tres, sin repetir (HU-21.1 E4, HU-21.2 E4 y E5, HU-22.1 E5, E8, E9);
 * - con la beca Suspendida y «Reanudar» no disponible (pausa), su motivo junto a lo que sí hay (HU-21.2 E3);
 * - en cualquier otro caso, solo botones.
 */
export function armarAccionesGestion(acciones: readonly AccionBecaDto[], estado: string): AccionesGestion {
  const propias = acciones.filter((a) => esAccionGestion(a.accion));
  const botones = ORDEN.filter((nombre) => propias.some((a) => a.accion === nombre && a.disponible)).map(
    (accion): BotonAccionGestion => ({
      accion,
      etiqueta: accion,
      variante: accion === "Revocar" ? "peligro" : "secundario",
    })
  );

  if (botones.length === 0) {
    return { botones, notas: sinRepetir(propias.map((a) => a.motivoNoDisponible)) };
  }

  const reanudar = propias.find((a) => a.accion === "Reanudar");
  if (estado.trim().toUpperCase() === "SUSPENDIDA" && reanudar && !reanudar.disponible) {
    return { botones, notas: sinRepetir([reanudar.motivoNoDisponible]) };
  }

  return { botones, notas: [] };
}

function sinRepetir(textos: readonly (string | null | undefined)[]): string[] {
  const vistos = new Set<string>();
  const resultado: string[] = [];
  for (const t of textos) {
    const limpio = t?.trim();
    if (limpio && !vistos.has(limpio)) {
      vistos.add(limpio);
      resultado.push(limpio);
    }
  }
  return resultado;
}
