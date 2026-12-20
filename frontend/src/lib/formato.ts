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

/**
 * Fecha corta («15 dic 2026»). Una fecha sin hora (`AAAA-MM-DD`, un `DateOnly` del backend) se muestra tal cual, sin
 * pasar por la zona horaria del dispositivo: con `new Date("2026-12-15")` un navegador en UTC-4 mostraría el día 14.
 * Una fecha con hora se muestra en la zona horaria de negocio.
 */
export function formatearFechaCorta(iso: string): string {
  const soloFecha = SOLO_FECHA.exec(iso);
  const fecha = soloFecha
    ? new Date(Date.UTC(Number(soloFecha[1]), Number(soloFecha[2]) - 1, Number(soloFecha[3]), 12))
    : new Date(iso);
  if (Number.isNaN(fecha.getTime())) {
    return iso;
  }
  return new Intl.DateTimeFormat("es-VE", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    timeZone: soloFecha ? "UTC" : ZONA_HORARIA_NEGOCIO,
  }).format(fecha);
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
