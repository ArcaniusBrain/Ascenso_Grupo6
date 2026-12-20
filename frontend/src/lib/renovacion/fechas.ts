/**
 * Fechas de la renovación (design §4 de `mostrar-renovacion`):
 * - `apertura` y `cierre` de la ventana son `DateOnly` («AAAA-MM-DD»): se muestran partiendo el texto, sin pasar por la
 *   zona horaria del dispositivo, con el formato de Figma 09 («15 dic 2026»).
 * - `solicitadaUtc`, `evaluadoUtc` y `resueltaUtc` son instantes: se muestran en UTC-4 (R20).
 */

const MESES = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"] as const;

const SOLO_FECHA = /^(\d{4})-(\d{2})-(\d{2})/;

/** Zona horaria de negocio (UTC-4, R20). */
export const ZONA_RENOVACION = "America/Caracas";

/** «2026-12-15» → «15 dic 2026». Si el texto no es una fecha, se devuelve tal cual. */
export function formatearDia(fecha: string): string {
  const partes = SOLO_FECHA.exec(fecha);
  if (!partes) {
    return fecha;
  }
  const mes = MESES[Number(partes[2]) - 1];
  return mes ? `${partes[3]} ${mes} ${partes[1]}` : fecha;
}

/** El día de cierre se incluye hasta las 23:59 (R20): «15 dic 2026, 23:59». */
export function formatearCierre(fecha: string): string {
  return `${formatearDia(fecha)}, 23:59`;
}

/** Un instante en UTC-4: «05 dic 2026, 10:30». */
export function formatearInstante(iso: string): string {
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return iso;
  }
  const partes = new Intl.DateTimeFormat("en-CA", {
    timeZone: ZONA_RENOVACION,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  }).formatToParts(fecha);
  const valor = (tipo: Intl.DateTimeFormatPartTypes) => partes.find((p) => p.type === tipo)?.value ?? "";
  return `${formatearDia(`${valor("year")}-${valor("month")}-${valor("day")}`)}, ${valor("hour")}:${valor("minute")}`;
}
