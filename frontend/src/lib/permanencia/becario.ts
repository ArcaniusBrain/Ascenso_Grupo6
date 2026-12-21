import type { TonoEstado } from "@/components/ui/Estado";
import type { ResultadoServidor } from "@/lib/bff/servidor";
import type { EvaluacionPermanenciaBecarioDto } from "@/lib/contratos/s5-permanencia";
import { cumpleResultado, etiquetaConsecuencia, etiquetaResultado, tonoResultado } from "@/lib/permanencia/etiquetas";

/**
 * Solo el becario titular ve la sección: S5 responde 404 a cualquier otro rol (design §8). El coordinador trabaja desde
 * `/permanencia` y su historial está en la línea de tiempo (HU-28.1).
 */
export const ROLES_SECCION_PERMANENCIA: readonly string[] = ["BECARIO"];

/** Textos técnicos (la HU no fija el literal; preguntas abiertas 4 y 8). */
export const SIN_EVALUACIONES = "Aún no hay evaluaciones de permanencia de esta beca.";
export const CONSECUENCIA_PENDIENTE = "Pendiente de definir por el coordinador";

export interface FilaCondicion {
  condicion: string;
  texto: string;
  tono: TonoEstado;
}

export interface UltimaEvaluacion {
  periodo: string;
  resultado: string;
  tono: TonoEstado;
  filas: FilaCondicion[];
  /** Con «Cumple», el mensaje de S5 (HU-25.2 E5). */
  mensajeCumple: string | null;
  /** Con «No cumple» (E4): condición incumplida, consecuencia y siguiente paso. Nunca la justificación interna. */
  incumplimiento: { condiciones: string; consecuencia: string; siguientePaso: string | null } | null;
  /** Con revocación, el mensaje de S5 de que la beca no se reactiva (E9). */
  avisoRevocacion: string | null;
}

export type ModeloPermanenciaBecario =
  /** 403 o 404: la beca no es de la persona; no se muestra nada (E6). */
  | { tipo: "oculta" }
  | { tipo: "error"; mensaje: string }
  | { tipo: "vacia"; texto: string }
  | {
      tipo: "evaluaciones";
      ultima: UltimaEvaluacion;
      anteriores: { clave: string; periodo: string; resultado: string; tono: TonoEstado }[];
    };

function filas(e: EvaluacionPermanenciaBecarioDto): FilaCondicion[] {
  // Sin `resultados` (S5 anterior a este cambio) solo se conocen las incumplidas.
  const resultados =
    e.resultados && e.resultados.length > 0
      ? e.resultados
      : e.condicionesIncumplidas.map((condicion) => ({ condicion, cumple: false }));
  return resultados.map((r) => ({ condicion: r.condicion, texto: r.cumple ? "Cumple" : "No cumple", tono: tonoResultado(r.cumple) }));
}

function ultima(e: EvaluacionPermanenciaBecarioDto): UltimaEvaluacion {
  const cumple = cumpleResultado(e.resultado);
  const revocada = (e.consecuencia ?? "").toUpperCase() === "REVOCACION";
  return {
    periodo: e.codigoPeriodo,
    resultado: etiquetaResultado(e.resultado),
    tono: tonoResultado(cumple),
    filas: filas(e),
    mensajeCumple: cumple ? (e.mensaje ?? null) : null,
    incumplimiento: cumple
      ? null
      : {
          condiciones: e.condicionesIncumplidas.join(", "),
          consecuencia: e.consecuencia ? etiquetaConsecuencia(e.consecuencia) : CONSECUENCIA_PENDIENTE,
          siguientePaso: e.siguientePaso?.trim() ? e.siguientePaso.trim() : null,
        },
    avisoRevocacion: revocada ? (e.mensaje ?? null) : null,
  };
}

/** Sección «Condiciones de permanencia» de «Mi beca» (Figma 09; HU-25.2 pasos 6 y 7). */
export function modeloPermanenciaBecario(
  respuesta: ResultadoServidor<EvaluacionPermanenciaBecarioDto[]>
): ModeloPermanenciaBecario {
  if (!respuesta.ok) {
    return respuesta.status === 403 || respuesta.status === 404 ? { tipo: "oculta" } : { tipo: "error", mensaje: respuesta.mensaje };
  }
  // S5 las envía de la más reciente a la más antigua; se ordena igual por si acaso.
  const evaluaciones = [...respuesta.datos].sort((a, b) => Date.parse(b.evaluadoUtc) - Date.parse(a.evaluadoUtc));
  if (evaluaciones.length === 0) {
    return { tipo: "vacia", texto: SIN_EVALUACIONES };
  }
  const [primera, ...resto] = evaluaciones;
  return {
    tipo: "evaluaciones",
    ultima: ultima(primera),
    anteriores: resto.map((e) => ({
      clave: e.evaluacionId,
      periodo: e.codigoPeriodo,
      resultado: etiquetaResultado(e.resultado),
      tono: tonoResultado(cumpleResultado(e.resultado)),
    })),
  };
}
