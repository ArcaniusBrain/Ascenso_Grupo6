/**
 * Formateadores visuales de presentación (sin reglas de negocio ni cálculos transaccionales).
 */

export function formatearMoneda(monto: number, moneda: string = "USD"): string {
  const simbolo = moneda.toUpperCase() === "USD" ? "$" : moneda.toUpperCase();
  const tieneDecimales = Math.abs(monto % 1) > 0.0001;
  const numero = new Intl.NumberFormat("es-VE", {
    minimumFractionDigits: tieneDecimales ? 2 : 0,
    maximumFractionDigits: 2,
  }).format(monto);

  return `${simbolo} ${numero}`;
}

/** Zona horaria de negocio de ASCENSO (UTC-4, R20): las fechas con hora se muestran siempre en ella. */
export const ZONA_HORARIA_NEGOCIO = "America/Caracas";

const SOLO_FECHA = /^(\d{4})-(\d{2})-(\d{2})$/;

/** Meses abreviados de Figma («15 dic 2026»): sin punto, a diferencia de `Intl` en español («dic.», «sept.»). */
const MESES = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"] as const;

interface PartesFecha {
  dia: string;
  mes: string;
  anio: string;
  hora: string;
  minuto: string;
}

/**
 * Día, mes, año, hora y minuto de una fecha. Una fecha sin hora (`AAAA-MM-DD`, un `DateOnly` del backend) se toma tal
 * cual, sin pasar por la zona horaria del dispositivo: con `new Date("2026-12-15")` un navegador en UTC-4 mostraría el
 * día 14. Una fecha con hora se lleva a la zona horaria de negocio (R20).
 */
function partesFecha(iso: string): PartesFecha | null {
  const soloFecha = SOLO_FECHA.exec(iso);
  if (soloFecha) {
    const mes = Number(soloFecha[2]);
    const dia = Number(soloFecha[3]);
    if (mes < 1 || mes > 12 || dia < 1 || dia > 31) {
      return null;
    }
    return { dia: soloFecha[3], mes: MESES[mes - 1], anio: soloFecha[1], hora: "00", minuto: "00" };
  }
  const fecha = new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return null;
  }
  const partes = new Intl.DateTimeFormat("en-US", {
    day: "2-digit",
    month: "numeric",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
    timeZone: ZONA_HORARIA_NEGOCIO,
  }).formatToParts(fecha);
  const valor = (tipo: Intl.DateTimeFormatPartTypes) => partes.find((p) => p.type === tipo)?.value ?? "";
  return {
    dia: valor("day"),
    mes: MESES[Number(valor("month")) - 1],
    anio: valor("year"),
    hora: valor("hour"),
    minuto: valor("minute"),
  };
}

/** Fecha corta de la plataforma: «15 dic 2026» (Figma). Si el texto no es una fecha, lo devuelve tal cual. */
export function formatearFechaCorta(iso: string): string {
  const p = partesFecha(iso);
  return p ? `${p.dia} ${p.mes} ${p.anio}` : iso;
}

/** Fecha y hora en UTC-4: «15 dic 2026, 09:40». Una fecha sin hora se muestra sin hora. */
export function formatearFechaHora(iso: string): string {
  const p = partesFecha(iso);
  if (!p) {
    return iso;
  }
  return SOLO_FECHA.test(iso) ? `${p.dia} ${p.mes} ${p.anio}` : `${p.dia} ${p.mes} ${p.anio}, ${p.hora}:${p.minuto}`;
}

export function etiquetaModalidadPago(modalidad: string): string {
  switch (modalidad.toUpperCase()) {
    case "MENSUAL":
      return "Pago mensual";
    case "SEMESTRAL":
      return "Pago semestral";
    case "DIRECTO_UNIVERSIDAD":
      return "Pago directo a universidad";
    default:
      return modalidad;
  }
}

export function etiquetaAlcance(alcance: string): string {
  return alcance.toUpperCase() === "COMPLETO" ? "Programa completo" : "Programa parcial";
}

export function etiquetaTipoDonante(tipo: string): string {
  return tipo.toUpperCase() === "ORGANIZACION" ? "Organización" : "Persona";
}

export function calcularBecasEstimadasDisponibles(
  presupuestoDisponible: number,
  montoPorPeriodo: number,
  duracionPeriodos: number
): number {
  const costoTotalBeca = montoPorPeriodo * duracionPeriodos;
  if (costoTotalBeca <= 0 || presupuestoDisponible <= 0) {
    return 0;
  }
  return Math.floor(presupuestoDisponible / costoTotalBeca);
}
