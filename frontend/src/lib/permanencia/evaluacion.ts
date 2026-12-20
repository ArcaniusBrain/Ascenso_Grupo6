import type { EvaluacionCumplimientoDto, EvaluacionCumplimientoRequest } from "@/lib/contratos/s5-permanencia";
import { formatearFechaCorta } from "@/lib/formato";
import { cumpleResultado, etiquetaResultado, tonoResultado } from "@/lib/permanencia/etiquetas";
import type { TonoEstado } from "@/components/ui/Estado";

/** Texto técnico (la HU no fija el literal; pregunta abierta 8): tras un «No cumple» falta aplicar la consecuencia. */
export const PENDIENTE_APLICAR_CONSECUENCIA = "Queda pendiente aplicar la consecuencia.";

/** Marca de cada condición: `null` = sin marcar. No hay valor por defecto (HU-25.1 paso 6). */
export type Marcas = Record<string, boolean | null>;

export function marcasIniciales(condiciones: readonly string[]): Marcas {
  return Object.fromEntries(condiciones.map((c) => [c, null]));
}

/**
 * Cuerpo del `POST`: una marca por condición vigente, en su orden. Las no marcadas viajan con `cumple: null` para que S5
 * responda el literal de HU-25.1 E5 («Indica si se cumple cada condición de permanencia.»).
 */
export function cuerpoEvaluacion(condiciones: readonly string[], marcas: Marcas): EvaluacionCumplimientoRequest {
  return { resultados: condiciones.map((condicion) => ({ condicion, cumple: marcas[condicion] ?? null })) };
}

export interface ResumenEvaluacion {
  resultado: string;
  tono: TonoEstado;
  fecha: string;
  filas: { condicion: string; texto: string; tono: TonoEstado }[];
  /** Con «No cumple», el aviso de que falta aplicar la consecuencia (HU-25.1 E4); con «Cumple», null (E3). */
  avisoPendiente: string | null;
}

export function resumenEvaluacion(evaluacion: EvaluacionCumplimientoDto): ResumenEvaluacion {
  const cumple = cumpleResultado(evaluacion.resultado);
  return {
    resultado: etiquetaResultado(evaluacion.resultado),
    tono: tonoResultado(cumple),
    fecha: formatearFechaCorta(evaluacion.evaluadoUtc),
    filas: evaluacion.resultados.map((r) => ({
      condicion: r.condicion,
      texto: r.cumple ? "Cumple" : "No cumple",
      tono: tonoResultado(r.cumple),
    })),
    avisoPendiente: cumple ? null : PENDIENTE_APLICAR_CONSECUENCIA,
  };
}

/**
 * Qué hacer ante un error al registrar: el mensaje del sistema tal cual y, si el reporte ya se evaluó en otra sesión
 * (409, E8) o las condiciones cambiaron (422 `CONDICIONES_DESACTUALIZADAS`), recargar la página para pintar el estado
 * vigente.
 */
export function reaccionErrorEvaluacion(error: { status: number; code?: string; message: string }): {
  mensaje: string;
  recargar: boolean;
} {
  const recargar = error.status === 409 || error.code === "CONDICIONES_DESACTUALIZADAS";
  return { mensaje: error.message, recargar };
}
