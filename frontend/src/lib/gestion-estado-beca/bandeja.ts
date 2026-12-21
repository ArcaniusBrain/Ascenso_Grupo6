import type { TonoEstado } from "@/components/ui/Estado";
import type { SuspensionVigentePrograma } from "@/lib/contratos/s4-gestion-estado";
import type { ResultadoServidor } from "@/lib/bff/servidor";

export type GrupoRevision = "pendiente" | "programada" | "indefinida";

export function grupoRevision(f: Pick<SuspensionVigentePrograma, "revisionAlcanzada" | "indefinida" | "fechaRevision">): GrupoRevision {
  if (f.indefinida || !f.fechaRevision) {
    return "indefinida";
  }
  return f.revisionAlcanzada ? "pendiente" : "programada";
}

const POSICION: Record<GrupoRevision, number> = { pendiente: 0, programada: 1, indefinida: 2 };

/**
 * Orden de la bandeja (design D3): primero las que llegaron a su fecha de revisión, por fecha; luego las programadas,
 * por fecha; al final las indefinidas, por antigüedad de la suspensión.
 */
export function ordenarBandeja<T extends SuspensionVigentePrograma>(filas: readonly T[]): T[] {
  return [...filas].sort((a, b) => {
    const ga = grupoRevision(a);
    const gb = grupoRevision(b);
    if (ga !== gb) {
      return POSICION[ga] - POSICION[gb];
    }
    if (ga === "indefinida") {
      return a.inicioUtc.localeCompare(b.inicioUtc);
    }
    // `AAAA-MM-DD` ordena bien como texto.
    return (a.fechaRevision ?? "").localeCompare(b.fechaRevision ?? "") || a.inicioUtc.localeCompare(b.inicioUtc);
  });
}

/** Etiqueta y tono de la columna «Revisión» (HU-21.3 E1, E3 y E5): ámbar solo para la revisión pendiente. */
export function revisionDeFila(f: Pick<SuspensionVigentePrograma, "revisionAlcanzada" | "indefinida" | "fechaRevision">): {
  texto: string;
  tono: TonoEstado;
} {
  switch (grupoRevision(f)) {
    case "pendiente":
      return { texto: "Revisión pendiente", tono: "alerta" };
    case "programada":
      return { texto: "Programada", tono: "neutro" };
    case "indefinida":
      return { texto: "Indefinida", tono: "neutro" };
  }
}

export interface EstadoBandeja {
  filas: SuspensionVigentePrograma[];
  /** Mensaje del sistema tal cual (por ejemplo el `403` de S4); con error no se muestran filas. */
  error: string | null;
  pendientes: number;
}

export function estadoBandeja(resultado: ResultadoServidor<SuspensionVigentePrograma[]>): EstadoBandeja {
  if (!resultado.ok) {
    return { filas: [], error: resultado.mensaje, pendientes: 0 };
  }
  const filas = ordenarBandeja(resultado.datos);
  return { filas, error: null, pendientes: filas.filter((f) => grupoRevision(f) === "pendiente").length };
}
