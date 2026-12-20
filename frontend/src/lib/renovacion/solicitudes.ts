import type { TonoEstado } from "@/components/ui/Estado";
import { SIN_PROGRAMAS } from "@/lib/becas/presentacion";
import type { FiltroEstadoSolicitud, SolicitudRenovacionResumenDto } from "@/lib/contratos/s4-renovacion";
import { formatearMoneda } from "@/lib/formato";
import { estadoEvaluacion, estadoSolicitud } from "@/lib/renovacion/etiquetas";
import { formatearInstante } from "@/lib/renovacion/fechas";

export { SIN_PROGRAMAS };

/** Filtro por estado de la bandeja (HU-26.2 paso 1): por defecto, las pendientes. */
export const FILTROS_ESTADO: readonly { valor: FiltroEstadoSolicitud; etiqueta: string }[] = [
  { valor: "PENDIENTE", etiqueta: "Pendientes" },
  { valor: "APROBADA", etiqueta: "Aprobadas" },
  { valor: "RECHAZADA", etiqueta: "Rechazadas" },
  { valor: "TODAS", etiqueta: "Todas" },
];

/** Vacío de la bandeja con el filtro por defecto (propuesto, design §6). */
export const SIN_PENDIENTES = "No hay solicitudes de renovación pendientes en tus programas.";
/** Vacío con otro filtro (propuesto, design §6). */
export const SIN_RESULTADOS_FILTRO = "No hay solicitudes con este filtro.";

export function normalizarFiltroEstado(valor: string | null | undefined): FiltroEstadoSolicitud {
  const v = (valor ?? "").trim().toUpperCase();
  return FILTROS_ESTADO.some((f) => f.valor === v) ? (v as FiltroEstadoSolicitud) : "PENDIENTE";
}

/** Solo un programa asignado se usa como filtro; cualquier otro valor equivale a «todos mis programas». */
export function normalizarFiltroPrograma(valor: string | null | undefined, asignados: readonly string[]): string | null {
  return valor && asignados.includes(valor) ? valor : null;
}

/** Query de `GET /api/v1/becas/renovaciones/solicitudes`. */
export function consultaSolicitudes(filtro: { estado: FiltroEstadoSolicitud; programaId: string | null }): string {
  const params = new URLSearchParams({ estado: filtro.estado });
  if (filtro.programaId) {
    params.set("programaId", filtro.programaId);
  }
  return `?${params.toString()}`;
}

/** Mensaje de la bandeja sin filas. */
export function mensajeSinSolicitudes(filtro: { estado: FiltroEstadoSolicitud; programaId: string | null }, sinProgramas: boolean): string {
  if (sinProgramas) {
    return SIN_PROGRAMAS;
  }
  return filtro.estado === "PENDIENTE" && !filtro.programaId ? SIN_PENDIENTES : SIN_RESULTADOS_FILTRO;
}

/** Programas del selector: solo los asignados al coordinador, con el nombre de S2. */
export function opcionesProgramas(
  programas: readonly { id: string; nombre: string }[],
  asignados: readonly string[]
): { valor: string; etiqueta: string }[] {
  const conocidos = new Map(programas.map((p) => [p.id, p.nombre]));
  return asignados.map((id) => ({ valor: id, etiqueta: conocidos.get(id) ?? "Programa sin nombre registrado" }));
}

export interface FilaSolicitud {
  id: string;
  becario: string;
  programa: string;
  periodo: string;
  monto: string;
  solicitada: string;
  evaluacion: { texto: string; tono: TonoEstado };
  estado: { texto: string; tono: TonoEstado };
  href: string;
}

/** Fila o tarjeta de `TablaResponsive` (design §1). */
export function filaSolicitud(item: SolicitudRenovacionResumenDto, nombresPrograma: ReadonlyMap<string, string>): FilaSolicitud {
  const evaluacion = estadoEvaluacion(item.resultadoCumplimiento);
  return {
    id: item.solicitudId,
    becario: item.nombreBecario,
    programa: nombresPrograma.get(item.programaId) ?? "Programa sin nombre registrado",
    periodo: item.codigoPeriodo,
    monto: formatearMoneda(item.montoComprometido, item.moneda),
    solicitada: formatearInstante(item.solicitadaUtc),
    evaluacion: item.periodoCumplimiento && item.resultadoCumplimiento
      ? { ...evaluacion, texto: `${evaluacion.texto}, ${item.periodoCumplimiento}` }
      : evaluacion,
    estado: estadoSolicitud(item.estado),
    href: `/renovaciones/${encodeURIComponent(item.becaId)}/${encodeURIComponent(item.solicitudId)}`,
  };
}
