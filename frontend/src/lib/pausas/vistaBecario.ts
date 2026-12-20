import type { PausasBeca, PausaVigente, SolicitudPausa } from "@/lib/contratos/s4-pausas";
import { TEXTOS_PAUSA } from "@/lib/pausas/etiquetas";

function esActiva(estado: string): boolean {
  return estado.trim().toUpperCase() === "ACTIVA";
}

/**
 * «Solicitar pausa» en la franja (Figma 09, design D2): solo el becario titular y solo con la beca *Activa*
 * (HU-27.1 FA-2). Es una ayuda de presentación: la regla la vuelve a aplicar S4 al recibir la solicitud.
 */
export function puedeSolicitarPausa(roles: readonly string[], esTitular: boolean, estadoBeca: string): boolean {
  const esBecario = roles.some((r) => r.trim().toUpperCase() === "BECARIO");
  return esBecario && esTitular && esActiva(estadoBeca);
}

/** Solicitudes de la más reciente a la más antigua. */
export function ordenarSolicitudes(solicitudes: readonly SolicitudPausa[]): SolicitudPausa[] {
  return [...solicitudes].sort((a, b) => Date.parse(b.solicitadaUtc) - Date.parse(a.solicitadaUtc));
}

export interface VistaPausa {
  /** La persona es la titular: solo sigue sus solicitudes, sin «Resolver» ni «Reactivar». */
  esTitular: boolean;
  /** El panel «Pausa» no se muestra con la beca *Activa* sin solicitudes ni pausa vigente. */
  mostrarPanel: boolean;
  /** Aviso de HU-27.1 FA-2 para el titular cuando la beca no está *Activa*. */
  avisoNoActiva: string | null;
  pausaVigente: PausaVigente | null;
  solicitudes: SolicitudPausa[];
  /** El coordinador puede reactivar solo si hay una pausa vigente (HU-27.2 FA-4). */
  puedeReactivar: boolean;
}

/** Qué muestra el panel «Pausa» a partir del estado de la beca y de `GET /pausas` (design D2 y D3). */
export function vistaPausa(pausas: PausasBeca, esTitular: boolean): VistaPausa {
  const activa = esActiva(pausas.estado);
  const solicitudes = ordenarSolicitudes(pausas.solicitudes);
  const vigente = pausas.pausaVigente;
  const avisoNoActiva = esTitular && !activa ? TEXTOS_PAUSA.soloBecaActiva : null;
  const hayContenido = solicitudes.length > 0 || vigente !== null;
  return {
    esTitular,
    mostrarPanel: hayContenido || avisoNoActiva !== null,
    avisoNoActiva,
    pausaVigente: vigente,
    solicitudes,
    puedeReactivar: !esTitular && vigente !== null,
  };
}
