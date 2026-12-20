import { ZONA_HORARIA_NEGOCIO } from "@/lib/formato";

const SOLO_FECHA = /^(\d{4})-(\d{2})-(\d{2})$/;

function sinPunto(mes: string): string {
  return mes.replace(/\.$/, "");
}

/**
 * Fecha y hora en UTC-4 (`America/Caracas`, sin horario de verano; R20): «21 feb 2027, 00:05» (design D6). Se arma
 * desde las partes para no depender del punto que algunos motores ponen tras el mes.
 */
export function formatearFechaHoraNegocio(iso: string): string {
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return iso;
  }
  const partes = new Intl.DateTimeFormat("es-VE", {
    day: "numeric",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
    timeZone: ZONA_HORARIA_NEGOCIO,
  }).formatToParts(fecha);
  const valor = (tipo: Intl.DateTimeFormatPartTypes) => partes.find((p) => p.type === tipo)?.value ?? "";
  return `${valor("day")} ${sinPunto(valor("month"))} ${valor("year")}, ${valor("hour")}:${valor("minute")}`;
}

/**
 * Fecha sin hora (`DateOnly`, AAAA-MM-DD) armada desde sus partes: «20 feb 2027». No pasa por la zona horaria del
 * dispositivo, así que no se corre un día (design D6).
 */
export function formatearDia(fecha: string): string {
  const partes = SOLO_FECHA.exec(fecha);
  if (!partes) {
    return fecha;
  }
  const mes = new Intl.DateTimeFormat("es-VE", { month: "short", timeZone: "UTC" }).format(
    new Date(Date.UTC(Number(partes[1]), Number(partes[2]) - 1, 1, 12))
  );
  return `${Number(partes[3])} ${sinPunto(mes)} ${partes[1]}`;
}

/** Fecha límite de reportes: vale hasta las 23:59 de ese día en UTC-4 (R20, HU-24.1 E8). */
export function formatearFechaLimite(fecha: string): string {
  return `${formatearDia(fecha)}, 23:59 (UTC-4)`;
}
