import type { DesembolsoVista } from "@/lib/desembolsos/estados";
import type { EstadoDesembolso } from "@/lib/contratos/s4-desembolsos";

/** Mes de la bandeja (1 a 12). */
export interface MesBandeja {
  anio: number;
  mes: number;
}

/** Desfase de la zona horaria de negocio (UTC-4, R20; America/Caracas no tiene horario de verano). */
const DESFASE_NEGOCIO_MS = -4 * 60 * 60 * 1000;

const MESES = [
  "enero",
  "febrero",
  "marzo",
  "abril",
  "mayo",
  "junio",
  "julio",
  "agosto",
  "septiembre",
  "octubre",
  "noviembre",
  "diciembre",
];

/** Mes en curso en UTC-4 (D9): el 31 dic 2026 a las 23:59 de Caracas sigue en diciembre. El reloj se inyecta. */
export function mesActual(ahora: Date): MesBandeja {
  const local = new Date(ahora.getTime() + DESFASE_NEGOCIO_MS);
  return { anio: local.getUTCFullYear(), mes: local.getUTCMonth() + 1 };
}

/** Hoy en UTC-4 como `AAAA-MM-DD` (fecha por defecto de un pago). */
export function hoyNegocio(ahora: Date): string {
  return new Date(ahora.getTime() + DESFASE_NEGOCIO_MS).toISOString().slice(0, 10);
}

const dos = (n: number) => String(n).padStart(2, "0");

/** Primer y último día del mes como `AAAA-MM-DD`, para `desde` y `hasta`. */
export function rangoMes({ anio, mes }: MesBandeja): { desde: string; hasta: string } {
  const ultimo = new Date(Date.UTC(anio, mes, 0)).getUTCDate();
  return { desde: `${anio}-${dos(mes)}-01`, hasta: `${anio}-${dos(mes)}-${dos(ultimo)}` };
}

/** `2026-12` → mes; cualquier otra cosa → null. */
export function parsearMes(valor: string | null | undefined): MesBandeja | null {
  const m = /^(\d{4})-(\d{2})$/.exec(valor ?? "");
  if (!m) {
    return null;
  }
  const mes = Number(m[2]);
  return mes >= 1 && mes <= 12 ? { anio: Number(m[1]), mes } : null;
}

export function claveMes({ anio, mes }: MesBandeja): string {
  return `${anio}-${dos(mes)}`;
}

export function desplazarMes({ anio, mes }: MesBandeja, delta: number): MesBandeja {
  const indice = anio * 12 + (mes - 1) + delta;
  return { anio: Math.floor(indice / 12), mes: (indice % 12) + 1 };
}

/** «Diciembre 2026». */
export function nombreMes({ anio, mes }: MesBandeja): string {
  const nombre = MESES[mes - 1] ?? "";
  return `${nombre.charAt(0).toUpperCase()}${nombre.slice(1)} ${anio}`;
}

export interface FiltroBandeja {
  mes: MesBandeja;
  programaId?: string | null;
  estado?: EstadoDesembolso | null;
}

/** Query string de `GET /api/v1/desembolsos`. */
export function consultaBandeja({ mes, programaId, estado }: FiltroBandeja): string {
  const { desde, hasta } = rangoMes(mes);
  const p = new URLSearchParams({ desde, hasta });
  if (programaId) {
    p.set("programaId", programaId);
  }
  if (estado) {
    p.set("estado", estado);
  }
  return `?${p.toString()}`;
}

/** Programados sin pago registrado: los que faltan por registrar (Figma 10). */
export function programadosPorRegistrar(filas: readonly Pick<DesembolsoVista, "estado" | "pagoPendiente">[]): number {
  return filas.filter((f) => f.estado === "Programado" && !f.pagoPendiente).length;
}

/** «Diciembre 2026, 2 programados por registrar» (Figma 10). */
export function resumenBandeja(mes: MesBandeja, filas: readonly Pick<DesembolsoVista, "estado" | "pagoPendiente">[]): string {
  const n = programadosPorRegistrar(filas);
  const detalle = n === 0 ? "ninguno por registrar" : n === 1 ? "1 programado por registrar" : `${n} programados por registrar`;
  return `${nombreMes(mes)}, ${detalle}`;
}

export const OPCIONES_ESTADO: { valor: EstadoDesembolso; etiqueta: string }[] = [
  { valor: "Programado", etiqueta: "Programado" },
  { valor: "Pagado", etiqueta: "Pagado" },
  { valor: "ConIncidencia", etiqueta: "Con incidencia" },
  { valor: "Aplazado", etiqueta: "Aplazado" },
  { valor: "Cancelado", etiqueta: "Cancelado" },
];

export function parsearEstado(valor: string | null | undefined): EstadoDesembolso | null {
  return OPCIONES_ESTADO.find((o) => o.valor === valor)?.valor ?? null;
}

/** Query string de `GET /api/v1/becas/calendarios`. */
export function consultaCalendarios(periodo: string, programaId?: string | null, soloIncompletos = false): string {
  const p = new URLSearchParams({ periodo });
  if (programaId) {
    p.set("programaId", programaId);
  }
  if (soloIncompletos) {
    p.set("soloIncompletos", "true");
  }
  return `?${p.toString()}`;
}
