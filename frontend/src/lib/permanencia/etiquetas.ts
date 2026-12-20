import type { TonoEstado } from "@/components/ui/Estado";

/**
 * Consecuencias en orden de gravedad (R41). Es un orden, no una secuencia obligatoria: el coordinador puede elegir
 * cualquiera de las que contempla la política, incluida la revocación directa (R19, HU-25.2 E11; DDD-19).
 */
export const CONSECUENCIAS_POR_GRAVEDAD = [
  { codigo: "LLAMADO_ATENCION", etiqueta: "Llamado de atención" },
  { codigo: "SUSPENSION", etiqueta: "Suspensión" },
  { codigo: "REVOCACION", etiqueta: "Revocación" },
] as const;

export interface OpcionConsecuencia {
  codigo: string;
  etiqueta: string;
}

const ETIQUETA_CONSECUENCIA = new Map<string, string>(CONSECUENCIAS_POR_GRAVEDAD.map((c) => [c.codigo, c.etiqueta]));

export function etiquetaConsecuencia(codigo: string | null | undefined): string {
  if (!codigo) {
    return "";
  }
  return ETIQUETA_CONSECUENCIA.get(codigo.trim().toUpperCase()) ?? codigo;
}

/** Solo los códigos conocidos, en orden de gravedad y sin repetir (los desconocidos no se ofrecen). */
export function ordenarPorGravedad(codigos: readonly string[]): OpcionConsecuencia[] {
  const pedidos = new Set(codigos.map((c) => c.trim().toUpperCase()));
  return CONSECUENCIAS_POR_GRAVEDAD.filter((c) => pedidos.has(c.codigo)).map((c) => ({ codigo: c.codigo, etiqueta: c.etiqueta }));
}

/** Las tres vías de entrega del reporte académico (HU-25.1). */
const ETIQUETA_VIA: Record<string, string> = {
  BECARIO: "Becario",
  ENLACE_UNIVERSIDAD: "Enlace de universidad",
  API_UNIVERSIDAD: "API de la universidad",
};

export function etiquetaVia(origen: string): string {
  return ETIQUETA_VIA[origen.trim().toUpperCase()] ?? origen;
}

export function cumpleResultado(resultado: string): boolean {
  return resultado.trim().toUpperCase() === "CUMPLE";
}

export function etiquetaResultado(resultado: string): string {
  return cumpleResultado(resultado) ? "Cumple" : "No cumple";
}

/** Verde para «Cumple» y ámbar para «No cumple» (Figma 09): ámbar solo para avisos. */
export function tonoResultado(cumple: boolean): TonoEstado {
  return cumple ? "exito" : "alerta";
}
