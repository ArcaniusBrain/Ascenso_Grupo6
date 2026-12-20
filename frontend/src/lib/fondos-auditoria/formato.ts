import { ZONA_HORARIA_NEGOCIO } from "@/lib/formato";

const FORMATO_FECHA_HORA = new Intl.DateTimeFormat("es-VE", {
  day: "2-digit",
  month: "short",
  year: "numeric",
  hour: "2-digit",
  minute: "2-digit",
  hourCycle: "h23",
  timeZone: ZONA_HORARIA_NEGOCIO,
});

/**
 * Fecha y hora en la zona horaria de negocio (UTC-4, R20), por ejemplo «14 dic 2026, 23:59»
 * (`mostrar-estado-financiero-auditoria`, design D8). Si el texto no es una fecha, se devuelve tal cual.
 */
export function formatearFechaHoraNegocio(iso: string): string {
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return iso;
  }

  const partes = Object.fromEntries(FORMATO_FECHA_HORA.formatToParts(fecha).map((p) => [p.type, p.value]));
  const mes = (partes.month ?? "").replace(".", "");
  return `${partes.day} ${mes} ${partes.year}, ${partes.hour}:${partes.minute}`;
}
