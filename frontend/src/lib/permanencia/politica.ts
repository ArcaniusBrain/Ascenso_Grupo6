import type { ResultadoServidor } from "@/lib/bff/servidor";
import type { ConfigurarPoliticaConsecuenciasRequest, PoliticaConsecuenciasDto } from "@/lib/contratos/s2-permanencia";
import { ordenarPorGravedad, type OpcionConsecuencia } from "@/lib/permanencia/etiquetas";

/** Ancla del panel «Condiciones de permanencia» de la vista de programa (acuerdo con Jesús; design §4). */
export const ANCLA_CONDICIONES = "condiciones-permanencia";

/** Texto técnico: la HU no fija el literal de una política sin definir (pregunta abierta 8). */
export const POLITICA_SIN_DEFINIR = "Aún no se ha definido la política de consecuencias.";

export type ModeloPolitica =
  /** 403 o 404: la sección no se pinta (HU-25.1 E7). */
  | { tipo: "oculta" }
  /** Programa sin condiciones de permanencia (E9): literal y enlace a las condiciones; no se ofrece guardar. */
  | { tipo: "sinCondiciones"; mensaje: string; enlace: string }
  | { tipo: "error"; mensaje: string }
  | {
      tipo: "politica";
      contempladas: OpcionConsecuencia[];
      descripcion: string | null;
      /** Texto cuando todavía no hay consecuencias contempladas. */
      vacio: string | null;
    };

/** Lo que muestra la sección «Política de consecuencias» según la respuesta de S2. */
export function modeloPolitica(respuesta: ResultadoServidor<PoliticaConsecuenciasDto>): ModeloPolitica {
  if (!respuesta.ok) {
    return respuesta.status === 403 || respuesta.status === 404 ? { tipo: "oculta" } : { tipo: "error", mensaje: respuesta.mensaje };
  }
  return modeloDesdeDto(respuesta.datos);
}

export function modeloDesdeDto(dto: PoliticaConsecuenciasDto): ModeloPolitica {
  if (!dto.tieneCondicionesPermanencia) {
    return {
      tipo: "sinCondiciones",
      mensaje: dto.mensajeSinCondiciones ?? "Este programa no tiene condiciones de permanencia definidas.",
      enlace: `#${ANCLA_CONDICIONES}`,
    };
  }
  const contempladas = ordenarPorGravedad(dto.contempladas ?? []);
  const descripcion = dto.descripcion?.trim() ? dto.descripcion.trim() : null;
  return {
    tipo: "politica",
    contempladas,
    descripcion,
    vacio: contempladas.length === 0 && !descripcion ? POLITICA_SIN_DEFINIR : null,
  };
}

/**
 * Cuerpo del `PUT`: las marcadas en orden de gravedad y la descripción sin espacios de sobra (opcional, pregunta
 * abierta 7). No se valida aquí que haya al menos una: S2 responde el literal de HU-25.1 E2 y se muestra tal cual.
 */
export function cuerpoPolitica(marcadas: readonly string[], descripcion: string): ConfigurarPoliticaConsecuenciasRequest {
  const texto = descripcion.trim();
  return {
    contempladas: ordenarPorGravedad(marcadas).map((c) => c.codigo),
    descripcion: texto ? texto : null,
  };
}
