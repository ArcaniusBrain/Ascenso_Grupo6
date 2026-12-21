import type {
  DecisionSolicitudPausa,
  MotivoPausa,
  ReactivarTrasPausaRequest,
  ResolverSolicitudPausaRequest,
  ResultadoVerificacion,
  SolicitudPausaRequest,
} from "@/lib/contratos/s4-pausas";

/**
 * Del formulario al cuerpo de la petición, sin validar reglas de negocio (design D2): lo vacío viaja como `null` o `0`
 * para que S4 responda con el mensaje literal de la HU, en su orden.
 */

export interface FormularioSolicitudPausa {
  motivo: string;
  duracion: string;
  explicacion: string;
}

export interface FormularioDecision {
  opcion: string;
  justificacion: string;
}

function textoONull(valor: string): string | null {
  const limpio = valor.trim();
  return limpio.length > 0 ? limpio : null;
}

function elegir<T extends string>(valor: string, permitidos: readonly T[]): T | null {
  const codigo = valor.trim().toUpperCase();
  return (permitidos as readonly string[]).includes(codigo) ? (codigo as T) : null;
}

const MOTIVOS: readonly MotivoPausa[] = ["LICENCIA_MEDICA", "RETIRO_TEMPORAL"];
const DECISIONES: readonly DecisionSolicitudPausa[] = ["APROBAR", "RECHAZAR"];
const VERIFICACIONES: readonly ResultadoVerificacion[] = ["FAVORABLE", "NO_FAVORABLE"];

/** Duración vacía o no numérica → `0` (S4 responde el mensaje de la duración mínima, D-3). */
export function leerDuracion(texto: string): number {
  const limpio = texto.trim();
  if (limpio.length === 0) {
    return 0;
  }
  const numero = Number(limpio);
  return Number.isFinite(numero) ? Math.trunc(numero) : 0;
}

export function armarSolicitudPausa(f: FormularioSolicitudPausa): SolicitudPausaRequest {
  return {
    motivo: elegir(f.motivo, MOTIVOS),
    duracionMeses: leerDuracion(f.duracion),
    explicacion: textoONull(f.explicacion),
  };
}

export function armarResolucion(f: FormularioDecision): ResolverSolicitudPausaRequest {
  return { decision: elegir(f.opcion, DECISIONES), justificacion: textoONull(f.justificacion) };
}

export function armarReactivacion(f: FormularioDecision): ReactivarTrasPausaRequest {
  return { verificacion: elegir(f.opcion, VERIFICACIONES), justificacion: textoONull(f.justificacion) };
}
