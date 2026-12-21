import type { ReporteAcademico } from "@/lib/contratos/s4-pausas";
import { formatearFechaCorta } from "@/lib/formato";
import { TEXTOS_PAUSA } from "@/lib/pausas/etiquetas";

/** El reporte más reciente por fecha de entrega (HU-27.2 paso 2), o null si no hay. */
export function reporteMasReciente(reportes: readonly ReporteAcademico[]): ReporteAcademico | null {
  return reportes.reduce<ReporteAcademico | null>(
    (masReciente, r) => (masReciente === null || Date.parse(r.entregadoUtc) > Date.parse(masReciente.entregadoUtc) ? r : masReciente),
    null
  );
}

export interface FilaReporte {
  etiqueta: string;
  valor: string;
}

/** Filas del reporte que el coordinador revisa antes de registrar la verificación. */
export function filasReporte(r: ReporteAcademico): FilaReporte[] {
  return [
    { etiqueta: "Periodo", valor: r.codigoPeriodo },
    { etiqueta: "Promedio", valor: new Intl.NumberFormat("es-VE", { maximumFractionDigits: 2 }).format(r.promedio) },
    { etiqueta: "Materias aprobadas", valor: String(r.materiasAprobadas) },
    { etiqueta: "Materias reprobadas", valor: String(r.materiasReprobadas) },
    { etiqueta: "Estado de matrícula", valor: r.estadoMatricula },
    { etiqueta: "Origen", valor: r.origenDescripcion || r.origen },
    { etiqueta: "Entregado", valor: `${formatearFechaCorta(r.entregadoUtc)}${r.tardio ? ", entregado tarde" : ""}` },
  ];
}

/** Confirmación de la reactivación según el estado que devuelve S4 (design D3). */
export function mensajeReactivacion(estadoBeca: string): string {
  return estadoBeca.trim().toUpperCase() === "ACTIVA" ? TEXTOS_PAUSA.becaActiva : TEXTOS_PAUSA.verificacionNoFavorable;
}
