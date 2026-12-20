/**
 * Zona horaria de negocio (UTC-4, R20); la misma que `ZONA_HORARIA_NEGOCIO` de `lib/formato.ts`. Se repite aquí para
 * que este módulo no tenga importaciones y su prueba pueda ejecutarlo en otro proceso con otra zona horaria.
 */
const ZONA_HORARIA_NEGOCIO = "America/Caracas";

const SOLO_FECHA = /^(\d{4})-(\d{2})-(\d{2})$/;

function aFecha(iso: string): { fecha: Date; zona: string } | null {
  const soloFecha = SOLO_FECHA.exec(iso);
  const fecha = soloFecha
    ? new Date(Date.UTC(Number(soloFecha[1]), Number(soloFecha[2]) - 1, Number(soloFecha[3]), 12))
    : new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return null;
  }
  // Una fecha sin hora (`DateOnly`) se muestra tal cual; una con hora, en la zona de negocio UTC-4 (R20).
  return { fecha, zona: soloFecha ? "UTC" : ZONA_HORARIA_NEGOCIO };
}

function partes(fecha: Date, zona: string, conHora: boolean): Record<string, string> {
  const formato = new Intl.DateTimeFormat("es-VE", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    ...(conHora ? { hour: "2-digit", minute: "2-digit", hourCycle: "h23" as const } : {}),
    timeZone: zona,
  });
  return Object.fromEntries(formato.formatToParts(fecha).map((p) => [p.type, p.value]));
}

/** Mes abreviado sin el punto de la abreviatura, como en Figma («15 nov 2026»). */
function mes(valor: string): string {
  return valor.replace(/\.$/, "");
}

/**
 * Fecha corta de una fila de la línea de tiempo («15 nov 2026», Figma 26:772), en UTC-4 sin depender de la zona del
 * navegador ni del servidor (design D4). Un texto que no es fecha se devuelve tal cual.
 */
export function fechaCorta(iso: string): string {
  const leida = aFecha(iso);
  if (!leida) {
    return iso;
  }
  const p = partes(leida.fecha, leida.zona, false);
  return `${p.day} ${mes(p.month)} ${p.year}`;
}

/** Fecha con hora de la vista completa y del detalle («15 nov 2026, 10:32»), en UTC-4. */
export function fechaConHora(iso: string): string {
  const leida = aFecha(iso);
  if (!leida) {
    return iso;
  }
  if (leida.zona === "UTC") {
    return fechaCorta(iso);
  }
  const p = partes(leida.fecha, leida.zona, true);
  return `${p.day} ${mes(p.month)} ${p.year}, ${p.hour}:${p.minute}`;
}
