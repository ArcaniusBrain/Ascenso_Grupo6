/**
 * Contratos de S6 para el estado financiero (RF-23 · HU-23.1) y la exportación para auditoría (RF-36 · HU-36.1),
 * copiados de `contracts/openapi.yaml` y cotejados con `EstadoFinanciero.cs` y `ExportarAuditoria.cs`
 * (`mostrar-estado-financiero-auditoria`, design «Inventario de rutas»).
 */

export type FormatoExportacion = "CSV" | "JSON";

export type EstadoExportacion = "PREPARANDO" | "LISTO" | "FALLIDO";

export type TipoExportacionAuditoria = "USO_FONDOS" | "REGISTRO_DECISIONES";

export interface DesgloseBecasFinancieroDto {
  activas: number;
  suspendidas: number;
  inactivas: number;
  revocadas: number;
  ofertasPendientesCantidad: number;
  renovacionesPendientesCantidad: number;
}

/** `GET /api/v1/reportes/financiero/programas/{programaId}`: cada consulta guarda una instantánea (`snapshotId`). */
export interface EstadoFinancieroDto {
  snapshotId: string;
  programaId: string;
  moneda: string;
  presupuestoTotal: number;
  comprometido: number;
  comprometidoBecas: number;
  comprometidoOfertasPendientes: number;
  comprometidoRenovacionesPendientes: number;
  desembolsado: number;
  disponible: number;
  desgloseBecas: DesgloseBecasFinancieroDto;
  sinMovimientos: boolean;
  calculadoEnUtc: string;
}

/** Cuerpo de `POST /api/v1/reportes/financiero/programas/{programaId}/exportaciones`. */
export interface SolicitarExportacionFinancieraRequest {
  snapshotId?: string | null;
  formato?: FormatoExportacion | null;
}

/** `ExportacionEstadoFinancieroDto` de S6 (`ExportacionFinancieraDto` en el contrato). */
export interface ExportacionFinancieraDto {
  exportacionId: string;
  programaId: string;
  snapshotId: string;
  formato: FormatoExportacion;
  estado: EstadoExportacion;
  mensaje?: string | null;
  nombreArchivo?: string | null;
  contentType?: string | null;
  tamanoBytes?: number | null;
  rutaDescarga?: string | null;
  solicitadoEnUtc: string;
  completadoEnUtc?: string | null;
}

/** Cuerpo de `POST /api/v1/reportes/auditoria/exportaciones` (`programaId` es texto; sin él, todos los programas). */
export interface SolicitarExportacionAuditoriaRequest {
  tipo: TipoExportacionAuditoria;
  programaId?: string | null;
  formato?: FormatoExportacion;
}

export interface ExportacionAuditoriaDto {
  exportacionId: string;
  tipo: TipoExportacionAuditoria;
  programaId?: string | null;
  formato: FormatoExportacion;
  estado: EstadoExportacion;
  mensajeEstado: string;
  nombreArchivo?: string | null;
  contentType?: string | null;
  tamanoBytes?: number | null;
  enlaceDescarga?: string | null;
  solicitadoEnUtc: string;
  completadoEnUtc?: string | null;
}
