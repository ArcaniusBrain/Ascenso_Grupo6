import type { TonoEstado } from "@/components/ui/Estado";
import type {
  AlertaEntregaTardiaDto,
  AlertaMatriculaNoReconocidaDto,
  BecaSeguimientoDto,
  ReporteAcademicoDto,
} from "@/lib/contratos/s5-reportes-academicos";
import { formatearFechaHoraNegocio } from "@/lib/reportes-academicos/fechas";

/** El mismo texto que usa S5 en las alertas cuando no conoce el nombre (hueco H2). */
export const NOMBRE_DESCONOCIDO = "becario sin nombre registrado";

/** Aviso de la lista del enlace mientras S3 no publique los nombres (design D5, hueco H2). */
export const AVISO_NOMBRES_FALTANTES =
  "Algunos becarios todavía no tienen su nombre registrado en el seguimiento académico. Identifícalos por su programa, su periodo y su código de estudiante.";

export const SIN_CODIGO = "Sin código";

/** Nombre del programa según S2; si S2 no respondió, un identificador corto para no dejar la celda vacía. */
export function nombrePrograma(programaId: string, nombres: ReadonlyMap<string, string>): string {
  return nombres.get(programaId) ?? `Programa ${programaId.slice(0, 8)}`;
}

function promedioVisible(promedio: number): string {
  return new Intl.NumberFormat("es-VE", { maximumFractionDigits: 2 }).format(promedio);
}

export interface FilaReporte {
  id: string;
  periodo: string;
  entregado: string;
  /** `origenDescripcion` de S5 tal cual (HU-24.2 E1, HU-24.3 E1). */
  origen: string;
  promedio: string;
  aprobadas: string;
  reprobadas: string;
  estadoMatricula: string;
  estado: { texto: string; tono: TonoEstado };
}

/**
 * Filas de la tabla de reportes, del más reciente al más antiguo. No traen acciones: ningún reporte se edita ni se
 * elimina (HU-24.2 E5, HU-24.3 E7).
 */
export function filasReportes(reportes: readonly ReporteAcademicoDto[]): FilaReporte[] {
  return [...reportes]
    .sort((a, b) => b.entregadoUtc.localeCompare(a.entregadoUtc))
    .map((r) => ({
      id: r.reporteId,
      periodo: r.codigoPeriodo,
      entregado: formatearFechaHoraNegocio(r.entregadoUtc),
      origen: r.origenDescripcion,
      promedio: promedioVisible(r.promedio),
      aprobadas: String(r.materiasAprobadas),
      reprobadas: String(r.materiasReprobadas),
      estadoMatricula: r.estadoMatricula,
      estado: r.tardio ? { texto: "Entrega tardía", tono: "alerta" } : { texto: "A tiempo", tono: "exito" },
    }));
}

export interface FilaAlerta {
  id: string;
  becaId: string;
  /** Mensaje de S5 tal cual (HU-24.1 E3, HU-24.3). */
  mensaje: string;
  programa: string;
  periodo: string;
  entregado: string;
  enlaceBeca: string;
}

/** Filas de las alertas de entrega tardía o de matrícula no reconocida. La alerta solo informa: no lleva acciones. */
export function filasAlertas(
  alertas: readonly (AlertaEntregaTardiaDto | AlertaMatriculaNoReconocidaDto)[],
  nombres: ReadonlyMap<string, string>
): FilaAlerta[] {
  return alertas.map((a) => ({
    id: a.reporteId,
    becaId: a.becaId,
    mensaje: a.mensaje,
    programa: nombrePrograma(a.programaId, nombres),
    periodo: a.codigoPeriodo,
    entregado: formatearFechaHoraNegocio(a.entregadoUtc),
    enlaceBeca: `/becas/${a.becaId}`,
  }));
}

export interface FilaBecario {
  becaId: string;
  nombre: string;
  programa: string;
  periodo: string;
  codigo: string;
  tieneCodigo: boolean;
  /** «Asignar código» o «Corregir código» (HU-24.3). */
  accionCodigo: string;
  enlaceDetalle: string;
}

export function filaBecario(b: BecaSeguimientoDto, nombres: ReadonlyMap<string, string>): FilaBecario {
  const codigo = b.codigoEstudiante?.trim() ?? "";
  return {
    becaId: b.becaId,
    nombre: b.nombreBecario?.trim() || NOMBRE_DESCONOCIDO,
    programa: nombrePrograma(b.programaId, nombres),
    periodo: b.codigoPeriodo,
    codigo: codigo || SIN_CODIGO,
    tieneCodigo: codigo !== "",
    accionCodigo: codigo ? "Corregir código" : "Asignar código",
    enlaceDetalle: `/mi-universidad/${b.becaId}`,
  };
}

export function filasBecarios(becarios: readonly BecaSeguimientoDto[], nombres: ReadonlyMap<string, string>): FilaBecario[] {
  return becarios.map((b) => filaBecario(b, nombres)).sort((a, b) => a.nombre.localeCompare(b.nombre, "es"));
}

/** Hay becarios sin nombre (hueco H2): la vista lo explica con un aviso informativo. */
export function faltanNombres(becarios: readonly BecaSeguimientoDto[]): boolean {
  return becarios.some((b) => !b.nombreBecario?.trim());
}

/** Mapa id → nombre de los programas de S2. */
export function mapaProgramas(programas: readonly { id: string; nombre: string }[] | null): Map<string, string> {
  return new Map((programas ?? []).map((p) => [p.id, p.nombre]));
}
