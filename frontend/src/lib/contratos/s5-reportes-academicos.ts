/**
 * Contratos de S5 para RF-24 (reportes académicos), copiados de `contracts/openapi.yaml` y verificados contra los DTO de
 * `Ascenso.S5.SeguimientoAcademico` (design D1 de `mostrar-reportes-academicos`). El bloque de RF-25 importa de aquí.
 */

/** `GET /api/v1/reportes-academicos?becaId=` (HU-24.1, HU-24.2, HU-24.3). */
export interface ReporteAcademicoDto {
  reporteId: string;
  becaId: string;
  codigoPeriodo: string;
  promedio: number;
  materiasAprobadas: number;
  materiasReprobadas: number;
  /** Texto tal cual lo registró el becario, el enlace o la universidad (ADR-29). */
  estadoMatricula: string;
  /** Clasificación de S5: INSCRITO, RETIRADO, CONGELADO, EGRESADO o NO_RECONOCIDO. */
  estadoMatriculaClasificado: string;
  /** BECARIO, ENLACE_UNIVERSIDAD o API_UNIVERSIDAD. */
  origen: string;
  /** «Becario», «Universidad del Norte» o «Universidad del Norte (integración)». */
  origenDescripcion: string;
  autorId: string;
  entregadoUtc: string;
  tardio: boolean;
}

/** `POST /api/v1/reportes-academicos`. Los datos ausentes viajan en `null` (HU-24.1 FA-1). */
export interface RegistrarReporteAcademicoRequest {
  becaId: string;
  codigoPeriodo: string | null;
  promedio: number | null;
  materiasAprobadas: number | null;
  materiasReprobadas: number | null;
  estadoMatricula: string | null;
}

export interface ReporteRegistradoDto {
  reporteId: string;
  becaId: string;
  codigoPeriodo: string;
  origen: string;
  tardio: boolean;
  entregadoUtc: string;
}

/** `GET|POST /api/v1/seguimiento/plazos-reporte` (HU-24.1 E7). `fechaLimite` es una fecha sin hora (AAAA-MM-DD). */
export interface PlazoReporteDto {
  plazoId: string;
  programaId: string;
  codigoPeriodo: string;
  fechaLimite: string;
}

export interface RegistrarPlazoReporteRequest {
  programaId: string;
  codigoPeriodo: string | null;
  fechaLimite: string | null;
}

/** `GET /api/v1/seguimiento/alertas-entrega-tardia` (HU-24.1 E3). */
export interface AlertaEntregaTardiaDto {
  reporteId: string;
  becaId: string;
  programaId: string;
  codigoPeriodo: string;
  nombreBecario: string;
  entregadoUtc: string;
  mensaje: string;
}

/** `GET /api/v1/seguimiento/alertas-matricula-no-reconocida` (HU-24.3, ADR-29 §4). */
export interface AlertaMatriculaNoReconocidaDto {
  reporteId: string;
  becaId: string;
  programaId: string;
  codigoPeriodo: string;
  nombreBecario: string;
  /** Texto exacto que envió la universidad (R37). */
  estadoMatricula: string;
  entregadoUtc: string;
  mensaje: string;
}

/** `GET /api/v1/seguimiento/universidad/becarios` (HU-24.2). */
export interface BecaSeguimientoDto {
  becaId: string;
  programaId: string;
  codigoPeriodo: string;
  /** Nulo mientras S3 no publique el nombre (hueco H2). */
  nombreBecario: string | null;
  codigoEstudiante?: string | null;
}

/** `PUT /api/v1/seguimiento/universidad/becarios/{becaId}/codigo-estudiante` (HU-24.3). */
export interface CodigoEstudianteDto {
  becaId: string;
  codigoEstudiante: string;
}
