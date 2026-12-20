import type { RegistrarReporteAcademicoRequest } from "@/lib/contratos/s5-reportes-academicos";

/** HU-24.1 FA-1 / Escenario 2 y HU-24.2 FA-2 / Escenario 6: el mismo texto que devuelve S5. */
export const MENSAJE_DATOS_INCOMPLETOS =
  "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.";

/** Estados del catálogo de ADR-29. Se sugieren, pero S5 acepta texto libre y lo clasifica. */
export const SUGERENCIAS_ESTADO_MATRICULA = ["Inscrito", "Retirado", "Congelado", "Egresado"] as const;

export interface ValoresReporte {
  codigoPeriodo: string;
  promedio: string;
  materiasAprobadas: string;
  materiasReprobadas: string;
  estadoMatricula: string;
}

export const VALORES_VACIOS: ValoresReporte = {
  codigoPeriodo: "",
  promedio: "",
  materiasAprobadas: "",
  materiasReprobadas: "",
  estadoMatricula: "",
};

/** Promedio con coma o punto decimal («16,5» o «16.5»); null si falta o no se puede leer. */
export function leerPromedio(texto: string): number | null {
  const limpio = texto.trim().replace(",", ".");
  if (!/^-?\d+(\.\d+)?$/.test(limpio)) {
    return null;
  }
  return Number(limpio);
}

/** Número entero de materias; null si falta o no es entero. Un negativo se envía y lo rechaza S5 con su mensaje. */
export function leerEntero(texto: string): number | null {
  const limpio = texto.trim();
  if (!/^-?\d+$/.test(limpio)) {
    return null;
  }
  return Number(limpio);
}

export type ResultadoFormulario =
  | { ok: true; cuerpo: RegistrarReporteAcademicoRequest }
  | { ok: false; mensaje: string };

/**
 * Arma el cuerpo de `POST /api/v1/reportes-academicos`. Si falta alguno de los cuatro datos, o no se puede leer, no se
 * envía y se muestra el mensaje literal de la HU (design D3). El periodo vacío viaja en `null` y lo resuelve S5.
 */
export function construirReporte(becaId: string, valores: ValoresReporte): ResultadoFormulario {
  const promedio = leerPromedio(valores.promedio);
  const materiasAprobadas = leerEntero(valores.materiasAprobadas);
  const materiasReprobadas = leerEntero(valores.materiasReprobadas);
  const estadoMatricula = valores.estadoMatricula.trim();

  if (promedio === null || materiasAprobadas === null || materiasReprobadas === null || estadoMatricula === "") {
    return { ok: false, mensaje: MENSAJE_DATOS_INCOMPLETOS };
  }

  return {
    ok: true,
    cuerpo: {
      becaId,
      codigoPeriodo: valores.codigoPeriodo.trim() || null,
      promedio,
      materiasAprobadas,
      materiasReprobadas,
      estadoMatricula,
    },
  };
}
