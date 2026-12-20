import type { BecaEnPausa, SolicitudPausaPendiente } from "@/lib/contratos/s4-pausas";

/** Diferencia de UTC-4 (R20): la zona horaria de negocio de ASCENSO no tiene horario de verano. */
const DESFASE_NEGOCIO_MS = -4 * 60 * 60 * 1000;

/** Fecha de negocio (AAAA-MM-DD en UTC-4) de un instante. El instante se inyecta: la lógica no lee el reloj. */
export function fechaNegocio(instante: Date): string {
  return new Date(instante.getTime() + DESFASE_NEGOCIO_MS).toISOString().slice(0, 10);
}

/** Nombre de cada programa por su id, a partir de `GET /api/v1/programas` de S2 (null si S2 no respondió). */
export function mapaProgramas(programas: readonly { id: string; nombre: string }[] | null): Map<string, string> {
  return new Map((programas ?? []).map((p) => [p.id, p.nombre]));
}

/** El nombre del programa o, si S2 no lo dio, su identificador corto: la bandeja sigue funcionando. */
export function nombrePrograma(programaId: string, mapa: ReadonlyMap<string, string>): string {
  return mapa.get(programaId) ?? programaId.slice(0, 8);
}

export interface FilaPendiente extends SolicitudPausaPendiente {
  nombreProgramaMostrado: string;
}

export interface FilaEnPausa extends BecaEnPausa {
  nombreProgramaMostrado: string;
  /** La pausa vence hoy (UTC-4): se destaca y todavía se puede reactivar (HU-27.2 E8). */
  venceHoy: boolean;
}

/** Pendientes tal cual las devuelve S4, de la más antigua a la más reciente. */
export function filasPendientes(
  pendientes: readonly SolicitudPausaPendiente[],
  mapa: ReadonlyMap<string, string>
): FilaPendiente[] {
  return [...pendientes]
    .sort((a, b) => Date.parse(a.solicitadaUtc) - Date.parse(b.solicitadaUtc))
    .map((p) => ({ ...p, nombreProgramaMostrado: nombrePrograma(p.programaId, mapa) }));
}

/** Becas en pausa tal cual las devuelve S4, por fecha de vencimiento, con la marca «Vence hoy». */
export function filasEnPausa(
  vigentes: readonly BecaEnPausa[],
  mapa: ReadonlyMap<string, string>,
  hoy: string
): FilaEnPausa[] {
  return [...vigentes]
    .sort((a, b) => a.fechaVencimiento.localeCompare(b.fechaVencimiento))
    .map((b) => ({
      ...b,
      nombreProgramaMostrado: nombrePrograma(b.programaId, mapa),
      venceHoy: b.fechaVencimiento === hoy,
    }));
}

/** «Nombre · V-12345678», con lo que S4 tenga del becario. */
export function textoBecario(nombre: string | null, cedula: string | null): string {
  const partes = [nombre ?? "Becario sin nombre registrado", cedula].filter(Boolean);
  return partes.join(" · ");
}
