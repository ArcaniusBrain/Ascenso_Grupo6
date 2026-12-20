/** Estado de un desembolso tal como lo muestra la escalera (Figma 09). */
export type EstadoPeldano = "pagado" | "programado" | "incidencia";

export interface DesembolsoEscalera {
  id: string;
  fecha: string;
  etiqueta: string;
  detalle: string;
  estado: EstadoPeldano;
}

export interface Peldano extends DesembolsoEscalera {
  /** Altura del peldaño en rem: crece con el avance, como la escalera de la marca. */
  alturaRem: number;
}

export const ALTURA_INICIAL_REM = 5.25;
export const PASO_REM = 2.5;

/** Ordena los desembolsos por fecha y asigna a cada uno un peldaño más alto que el anterior. */
export function calcularPeldanos(desembolsos: readonly DesembolsoEscalera[]): Peldano[] {
  return [...desembolsos]
    .sort((a, b) => a.fecha.localeCompare(b.fecha))
    .map((d, i) => ({ ...d, alturaRem: ALTURA_INICIAL_REM + i * PASO_REM }));
}
