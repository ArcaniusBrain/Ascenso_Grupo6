/**
 * Contratos de S5 para la permanencia (RF-25, HU-25.1 y HU-25.2), copiados de `EvaluacionesCumplimiento.cs`,
 * `MisEvaluacionesPermanencia.cs` y `contracts/openapi.yaml` (design §1, rutas 4 a 7 de `mostrar-permanencia`).
 */

/** Vía por la que llegó el reporte (`OrigenReporte`). */
export type OrigenReporte = "BECARIO" | "ENLACE_UNIVERSIDAD" | "API_UNIVERSIDAD";

/** Reporte pendiente de evaluación (`GET /api/v1/seguimiento/evaluaciones-cumplimiento/pendientes`). */
export interface ReportePendienteEvaluacionDto {
  reporteId: string;
  becaId: string;
  programaId: string;
  codigoPeriodo: string;
  nombreBecario: string;
  origen: OrigenReporte | string;
  tardio: boolean;
  entregadoUtc: string;
}

/** `mensaje` solo viene con la lista vacía (HU-25.1 E6). */
export interface PendientesEvaluacionDto {
  items: ReportePendienteEvaluacionDto[];
  mensaje?: string | null;
}

export interface ResultadoCondicionDto {
  condicion: string;
  cumple: boolean;
}

export type ResultadoGlobal = "CUMPLE" | "NO_CUMPLE";

/** Evaluación registrada (`POST …/evaluacion-cumplimiento`, 201). */
export interface EvaluacionCumplimientoDto {
  evaluacionId: string;
  reporteId: string;
  becaId: string;
  codigoPeriodo: string;
  resultado: ResultadoGlobal | string;
  resultados: ResultadoCondicionDto[];
  condicionesIncumplidas: string[];
  evaluadorId: string;
  evaluadoUtc: string;
}

/** Reporte académico (lectura, `ReporteAcademicoDto`). */
export interface ReporteAcademicoDto {
  reporteId: string;
  becaId: string;
  codigoPeriodo: string;
  promedio: number;
  materiasAprobadas: number;
  materiasReprobadas: number;
  estadoMatricula: string;
  estadoMatriculaClasificado: string;
  origen: OrigenReporte | string;
  origenDescripcion: string;
  autorId: string;
  entregadoUtc: string;
  tardio: boolean;
}

/** Reporte con las condiciones vigentes del programa (`GET /api/v1/reportes-academicos/{id}/evaluacion-cumplimiento`). */
export interface ReporteParaEvaluarDto {
  reporte: ReporteAcademicoDto;
  programaId: string;
  condiciones: string[];
  mensajeSinCondiciones?: string | null;
  evaluacion?: EvaluacionCumplimientoDto | null;
}

/** Marca de una condición; `cumple: null` cuenta como sin marcar (HU-25.1 FA-3). */
export interface MarcaCondicionRequest {
  condicion: string;
  cumple: boolean | null;
}

export interface EvaluacionCumplimientoRequest {
  resultados: MarcaCondicionRequest[];
}

/**
 * Lo que ve el becario de su evaluación (`GET /api/v1/seguimiento/mis-evaluaciones-permanencia?becaId=`). Sin la
 * justificación interna del coordinador. `resultados` es el campo aditivo de este cambio (design §7).
 */
export interface EvaluacionPermanenciaBecarioDto {
  evaluacionId: string;
  codigoPeriodo: string;
  resultado: ResultadoGlobal | string;
  condicionesIncumplidas: string[];
  consecuencia?: string | null;
  siguientePaso?: string | null;
  mensaje?: string | null;
  evaluadoUtc: string;
  resultados?: ResultadoCondicionDto[];
}
