import type { ResultadoServidor } from "@/lib/bff/servidor";
import type { CasoPendienteConsecuenciaDto } from "@/lib/contratos/s4-permanencia";
import type { PendientesEvaluacionDto } from "@/lib/contratos/s5-permanencia";
import { formatearFechaCorta } from "@/lib/formato";
import { etiquetaVia } from "@/lib/permanencia/etiquetas";

/** Literal de S5 para la lista vacía (HU-25.1 E6); se usa si S5 no lo envía. */
export const SIN_REPORTES_PENDIENTES = "No hay reportes académicos pendientes de evaluar.";
/** Texto técnico: S4 no envía mensaje de lista vacía y la HU no lo fija (design §3, pregunta abierta 8). */
export const SIN_CONSECUENCIAS_PENDIENTES = "No hay consecuencias pendientes de aplicar.";
export const PROGRAMA_SIN_NOMBRE = "Programa sin nombre registrado";
export const BECARIO_SIN_NOMBRE = "Becario sin nombre registrado";

export interface OpcionPrograma {
  valor: string;
  etiqueta: string;
}

/** Solo los programas asignados al coordinador, con el nombre de S2 si lo hay. */
export function opcionesPrograma(
  programasAsignados: readonly string[],
  catalogo: readonly { id: string; nombre: string }[]
): OpcionPrograma[] {
  const nombres = new Map(catalogo.map((p) => [p.id, p.nombre]));
  return programasAsignados
    .map((id) => ({ valor: id, etiqueta: nombres.get(id) ?? PROGRAMA_SIN_NOMBRE }))
    .sort((a, b) => a.etiqueta.localeCompare(b.etiqueta, "es"));
}

/** El programa pedido en `?programa=` solo si es uno de los asignados; si no, todos los asignados (null). */
export function programaFiltrado(pedido: string | undefined | null, programasAsignados: readonly string[]): string | null {
  return pedido && programasAsignados.includes(pedido) ? pedido : null;
}

export function consultaPrograma(programaId: string | null): string {
  return programaId ? `?programaId=${encodeURIComponent(programaId)}` : "";
}

export interface FilaReporte {
  reporteId: string;
  becario: string;
  programa: string;
  periodo: string;
  via: string;
  entregado: string;
  tardio: boolean;
  href: string;
}

export interface FilaConsecuencia {
  clave: string;
  becario: string;
  programa: string;
  periodo: string;
  condicion: string;
  estadoBeca: string;
  href: string;
}

export function rutaEvaluarReporte(reporteId: string): string {
  return `/permanencia/reportes/${encodeURIComponent(reporteId)}`;
}

export function rutaAplicarConsecuencia(becaId: string, evaluacionId: string): string {
  return `/permanencia/consecuencias/${encodeURIComponent(becaId)}?evaluacion=${encodeURIComponent(evaluacionId)}`;
}

export type ModeloBandeja =
  /** Sin programas asignados o un programa ajeno: 403 sin datos (HU-25.1 E10). */
  | { tipo: "accesoDenegado"; mensaje: string }
  | {
      tipo: "bandeja";
      reportes: FilaReporte[];
      vacioReportes: string;
      errorReportes: string | null;
      consecuencias: FilaConsecuencia[];
      vacioConsecuencias: string;
      errorConsecuencias: string | null;
    };

/**
 * Las dos superficies de la bandeja «Permanencia» (HU-25.1 paso 4 y HU-25.2 pasos 1 y 2). Con un 403 de cualquiera de
 * los dos servicios no se muestra ninguna fila.
 */
export function modeloBandeja(
  reportes: ResultadoServidor<PendientesEvaluacionDto>,
  consecuencias: ResultadoServidor<CasoPendienteConsecuenciaDto[]>,
  catalogo: readonly { id: string; nombre: string }[]
): ModeloBandeja {
  const denegado = [reportes, consecuencias].find((r) => !r.ok && r.status === 403);
  if (denegado && !denegado.ok) {
    return { tipo: "accesoDenegado", mensaje: denegado.mensaje };
  }

  const nombres = new Map(catalogo.map((p) => [p.id, p.nombre]));
  const programa = (id: string) => nombres.get(id) ?? PROGRAMA_SIN_NOMBRE;

  return {
    tipo: "bandeja",
    reportes: reportes.ok
      ? reportes.datos.items.map((r) => ({
          reporteId: r.reporteId,
          becario: r.nombreBecario || BECARIO_SIN_NOMBRE,
          programa: programa(r.programaId),
          periodo: r.codigoPeriodo,
          via: etiquetaVia(r.origen),
          entregado: formatearFechaCorta(r.entregadoUtc),
          tardio: r.tardio,
          href: rutaEvaluarReporte(r.reporteId),
        }))
      : [],
    vacioReportes: (reportes.ok ? reportes.datos.mensaje : null) ?? SIN_REPORTES_PENDIENTES,
    errorReportes: reportes.ok ? null : reportes.mensaje,
    consecuencias: consecuencias.ok
      ? consecuencias.datos.map((c) => ({
          clave: c.evaluacionCumplimientoId,
          becario: c.nombreBecario || BECARIO_SIN_NOMBRE,
          programa: programa(c.programaId),
          periodo: c.codigoPeriodo,
          condicion: c.condicionesIncumplidas.join(", "),
          estadoBeca: c.estadoBeca,
          href: rutaAplicarConsecuencia(c.becaId, c.evaluacionCumplimientoId),
        }))
      : [],
    vacioConsecuencias: SIN_CONSECUENCIAS_PENDIENTES,
    errorConsecuencias: consecuencias.ok ? null : consecuencias.mensaje,
  };
}
