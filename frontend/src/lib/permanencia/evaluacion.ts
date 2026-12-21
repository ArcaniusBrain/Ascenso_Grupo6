import type {
  EvaluacionCumplimientoDto,
  EvaluacionCumplimientoRequest,
  ReporteParaEvaluarDto,
} from "@/lib/contratos/s5-permanencia";
import { formatearFechaCorta } from "@/lib/formato";
import { cumpleResultado, etiquetaResultado, tonoResultado } from "@/lib/permanencia/etiquetas";
import type { TonoEstado } from "@/components/ui/Estado";

/** Texto técnico (la HU no fija el literal; pregunta abierta 8): tras un «No cumple» falta aplicar la consecuencia. */
export const PENDIENTE_APLICAR_CONSECUENCIA = "Queda pendiente aplicar la consecuencia.";

/** Marca de cada condición: `null` = sin marcar. No hay valor por defecto (HU-25.1 paso 6). */
export type Marcas = Record<string, boolean | null>;

/** Texto cuando el programa no tiene condiciones y S5 no manda el suyo (mismo literal que la política, HU-25.1 E9). */
export const SIN_CONDICIONES = "Este programa no tiene condiciones de permanencia definidas.";

/**
 * Qué muestra «Evaluar reporte» (design D-evaluar): la evaluación registrada en solo lectura, el aviso de que el
 * programa no tiene condiciones (no hay nada que marcar) o el formulario con una fila por condición.
 */
export type VistaEvaluacion =
  | { tipo: "registrada"; evaluacion: EvaluacionCumplimientoDto }
  | { tipo: "sinCondiciones"; mensaje: string }
  | { tipo: "formulario"; condiciones: string[] };

export function vistaEvaluacion(
  datos: Pick<ReporteParaEvaluarDto, "condiciones" | "mensajeSinCondiciones" | "evaluacion">,
  registrada: EvaluacionCumplimientoDto | null = null
): VistaEvaluacion {
  const evaluacion = registrada ?? datos.evaluacion ?? null;
  if (evaluacion) {
    return { tipo: "registrada", evaluacion };
  }
  if (datos.condiciones.length === 0) {
    return { tipo: "sinCondiciones", mensaje: datos.mensajeSinCondiciones ?? SIN_CONDICIONES };
  }
  return { tipo: "formulario", condiciones: datos.condiciones };
}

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
