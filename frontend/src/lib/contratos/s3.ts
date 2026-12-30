/**
 * Contratos TypeScript alineados 1-a-1 con los DTOs de Ascenso.S3.PostulacionEvaluacion
 * y contracts/openapi.yaml (RF-01 a RF-05). Todas las llamadas cliente pasan exclusivamente
 * por el BFF de Next.js (`llamarApiBff`, ADR-28).
 */

import { llamarApiBff } from "@/lib/bff/client";

export type TipoCriterioElegibilidad =
  | "PROMEDIO_MINIMO"
  | "CARRERA_ESPECIFICA"
  | "UMBRAL_INGRESO";

export type OperadorCriterio =
  | "MAYOR_O_IGUAL"
  | "MENOR_O_IGUAL"
  | "IGUAL"
  | "EN_LISTA";

export type CondicionMatricula = "Matriculado" | "Admitido";

export type EstadoPostulacion =
  | "Recibida"
  | "EnVerificacion"
  | "NoElegible"
  | "EnEvaluacion"
  | "Otorgada"
  | "Rechazada"
  | "Retirada";

export type EstadoDocumentoCargado =
  | "Faltante"
  | "Cargado"
  | "Validado"
  | "Rechazado";

export type MotivoRetiro =
  | "Voluntario"
  | "OfertaRechazada"
  | "OfertaExpirada";

export type ViaDatosAcademicos =
  | "API_UNIVERSIDAD"
  | "REGISTRO_MANUAL"
  | "NO_APLICA";

export type EstadoRegistroPostulante = "ACTIVO" | "COMPLETANDO_REGISTRO" | string;

export interface CriterioElegibilidadDto {
  tipo: TipoCriterioElegibilidad;
  operador: OperadorCriterio;
  valor: string | null;
}

export interface DocumentoRequeridoDto {
  nombre: string | null;
  obligatorio: boolean;
}

export interface CicloPostulacionDto {
  id: string;
  programaId: string;
  codigoPeriodo: string;
  fechaApertura: string;
  fechaCierre: string;
  cupoNuevos: number;
  publicado: boolean;
  fechaPublicacionUtc: string | null;
  version: number;
  criterios: CriterioElegibilidadDto[];
  documentos: DocumentoRequeridoDto[];
}

export interface ListaCiclosDto {
  ciclos: CicloPostulacionDto[];
  mensaje: string | null;
}

export interface VentanaCicloDto {
  cicloId: string;
  admitePostulaciones: boolean;
  codigoEstado: string;
  mensaje: string | null;
  inscripcionesUniversidadIniciadas: boolean;
  fechaApertura: string;
  fechaCierre: string;
  inicioInscripcionesUniversidad: string | null;
}

export interface CrearCicloRequest {
  programaId: string;
  codigoPeriodo?: string | null;
  fechaApertura: string;
  fechaCierre: string;
  cupoNuevos?: number | null;
  criterios?: CriterioElegibilidadDto[] | null;
  documentos?: DocumentoRequeridoDto[] | null;
}

export interface ActualizarCicloRequest {
  fechaApertura?: string | null;
  fechaCierre?: string | null;
  cupoNuevos?: number | null;
  criterios?: CriterioElegibilidadDto[] | null;
  documentos?: DocumentoRequeridoDto[] | null;
}

export interface PerfilPostulanteDto {
  usuarioId: string;
  estadoRegistro: EstadoRegistroPostulante;
  cedula: string | null;
  correo: string | null;
  telefono: string | null;
  universidadId: string | null;
  condicion: CondicionMatricula | null;
  carrera: string | null;
  periodoActual: string | null;
  ingresoFamiliar: number | null;
  monedaIngreso: string | null;
  composicionFamiliar: number | null;
  seccionPersonalAcademicaCompleta: boolean;
  seccionSocioeconomicaCompleta: boolean;
  seccionesCompletas: boolean;
  camposFaltantesPersonalAcademica: string[];
  camposFaltantesSocioeconomica: string[];
  camposFaltantes: string[];
  mensajeFaltantesPersonalAcademica: string | null;
  mensajeFaltantesSocioeconomica: string | null;
  version: number;
  actualizadoEnUtc: string | null;
}

export interface ActualizarMiPerfilRequest {
  cedula?: string | null;
  correo?: string | null;
  telefono?: string | null;
  universidadId?: string | null;
  condicion?: CondicionMatricula | null;
  carrera?: string | null;
  periodoActual?: string | null;
  ingresoFamiliar?: number | null;
  monedaIngreso?: string | null;
  composicionFamiliar?: number | null;
}

export interface DatosSocioeconomicosDto {
  ingresoFamiliar: number;
  monedaIngreso: string;
  composicionFamiliar: number;
}

export interface CopiaPerfilDto {
  tomadaEnUtc: string;
  universidadId: string;
  condicion: CondicionMatricula;
  carrera: string;
  periodoActual: string;
  datosSocioeconomicos: DatosSocioeconomicosDto | null;
}

export interface DocumentoCargadoDto {
  id: string;
  nombre: string;
  obligatorio: boolean;
  estado: EstadoDocumentoCargado;
  nombreArchivoOriginal: string | null;
  tipoMime: string | null;
  tamanoBytes: number | null;
  cargadoEnUtc: string | null;
  motivoRechazo: string | null;
  fechaLimiteResubida: string | null;
  rechazadoEnUtc: string | null;
}

export interface MotivoNoElegibilidadDto {
  criteriosIncumplidos: string[];
  resumen: string;
}

export interface PostulacionDto {
  id: string;
  postulanteId: string;
  cicloId: string;
  programaId: string;
  codigoPeriodo: string;
  estado: EstadoPostulacion;
  fechaPostulacionUtc: string;
  fechaRetiroUtc: string | null;
  motivoRetiro: MotivoRetiro | null;
  justificacionRetiro: string | null;
  ofertaPendienteId: string | null;
  copiaPerfil: CopiaPerfilDto;
  documentos: DocumentoCargadoDto[];
  version: number;
  correlationId: string | null;
  motivoNoElegibilidad: MotivoNoElegibilidadDto | null;
}

export interface ListaDocumentosPostulacionDto {
  postulacionId: string;
  estadoPostulacion: EstadoPostulacion;
  completa: boolean;
  faltantesObligatorios: string[];
  mensajeEstado: string;
  documentos: DocumentoCargadoDto[];
}

export interface CargarDocumentoRequest {
  nombreArchivoOriginal: string;
  tipoMime?: string | null;
  contenidoBase64: string;
}

export interface CargaDocumentoResultadoDto {
  postulacionId: string;
  estadoPostulacion: EstadoPostulacion;
  completa: boolean;
  mensajeEstado: string;
  documento: DocumentoCargadoDto;
  version: number;
}

export interface EnlaceDescargaDocumentoDto {
  postulacionId: string;
  documentoId: string;
  nombreDocumento: string;
  nombreArchivoOriginal: string | null;
  urlTemporal: string;
  expiraEnUtc: string;
}

export interface RechazarDocumentoRequest {
  motivo: string;
  fechaLimiteResubida: string;
}

export interface RechazoDocumentoResultadoDto {
  postulacionId: string;
  estadoPostulacion: EstadoPostulacion;
  documento: DocumentoCargadoDto;
  correlationId: string;
  version: number;
}

export interface VerificacionElegibilidadResultadoDto {
  postulacionId: string;
  estado: EstadoPostulacion;
  elegible: boolean;
  pendientePromedio: boolean;
  motivoNoElegibilidad: MotivoNoElegibilidadDto | null;
  viaEntradaPromedio: ViaDatosAcademicos;
  origenPromedio: string | null;
  mensajeInformativo: string | null;
  correlationId: string | null;
  version: number;
}

export interface AnularNoElegibleRequest {
  justificacion: string;
}

export interface AnulacionNoElegibleResultadoDto {
  postulacionId: string;
  estado: EstadoPostulacion;
  correlationId: string;
  version: number;
}

export interface CrearPostulacionRequest {
  cicloId: string;
}

export interface RetirarPostulacionRequest {
  confirmado: boolean;
  justificacion?: string | null;
}

export interface RetiroPostulacionResultadoDto {
  id: string;
  estado: EstadoPostulacion;
  fechaRetiroUtc: string | null;
  motivoRetiro: MotivoRetiro | null;
  correlationId: string;
  version: number;
  retiroEjecutado: boolean;
}

export interface PostulacionRetiradaResumenDto {
  id: string;
  postulanteId: string;
  cicloId: string;
  programaId: string;
  codigoPeriodo: string;
  estado: EstadoPostulacion;
  fechaRetiroUtc: string | null;
  motivoRetiro: MotivoRetiro | null;
  justificacionRetiro: string | null;
}

export interface ListaRetirosCicloDto {
  cicloId: string;
  retiros: PostulacionRetiradaResumenDto[];
  mensaje: string | null;
}

export interface FiltrosCiclos {
  programaId?: string;
  codigoPeriodo?: string;
  soloPublicados?: boolean;
}

export function rutaListarCiclos(filtros: FiltrosCiclos = {}): string {
  const params = new URLSearchParams();
  if (filtros.programaId) {
    params.set("programaId", filtros.programaId);
  }
  if (filtros.codigoPeriodo) {
    params.set("codigoPeriodo", filtros.codigoPeriodo);
  }
  if (filtros.soloPublicados !== undefined) {
    params.set("soloPublicados", String(filtros.soloPublicados));
  }
  const query = params.toString();
  return query ? `/api/v1/ciclos?${query}` : "/api/v1/ciclos";
}

export function rutaVentanaCiclo(cicloId: string, universidadId?: string | null): string {
  const base = `/api/v1/ciclos/${encodeURIComponent(cicloId)}/ventana`;
  return universidadId ? `${base}?universidadId=${encodeURIComponent(universidadId)}` : base;
}

export function rutaListarPostulaciones(cicloId?: string | null): string {
  const base = "/api/v1/postulaciones";
  return cicloId ? `${base}?cicloId=${encodeURIComponent(cicloId)}` : base;
}

export function listarCiclosBff(filtros: FiltrosCiclos = {}): Promise<ListaCiclosDto> {
  return llamarApiBff<ListaCiclosDto>(rutaListarCiclos(filtros), { method: "GET" });
}

export function obtenerCicloBff(cicloId: string): Promise<CicloPostulacionDto> {
  return llamarApiBff<CicloPostulacionDto>(`/api/v1/ciclos/${encodeURIComponent(cicloId)}`, { method: "GET" });
}

export function crearCicloBff(body: CrearCicloRequest): Promise<CicloPostulacionDto> {
  return llamarApiBff<CicloPostulacionDto>("/api/v1/ciclos", { method: "POST", body });
}

export function actualizarCicloBff(cicloId: string, body: ActualizarCicloRequest): Promise<CicloPostulacionDto> {
  return llamarApiBff<CicloPostulacionDto>(`/api/v1/ciclos/${encodeURIComponent(cicloId)}`, {
    method: "PUT",
    body,
  });
}

export function publicarCicloBff(cicloId: string): Promise<CicloPostulacionDto> {
  return llamarApiBff<CicloPostulacionDto>(`/api/v1/ciclos/${encodeURIComponent(cicloId)}/publicar`, {
    method: "POST",
    body: {},
  });
}

export function consultarVentanaCicloBff(cicloId: string, universidadId?: string | null): Promise<VentanaCicloDto> {
  return llamarApiBff<VentanaCicloDto>(rutaVentanaCiclo(cicloId, universidadId), { method: "GET" });
}

export function listarRetirosCicloBff(cicloId: string): Promise<ListaRetirosCicloDto> {
  return llamarApiBff<ListaRetirosCicloDto>(`/api/v1/ciclos/${encodeURIComponent(cicloId)}/retiros`, {
    method: "GET",
  });
}

export function obtenerMiPerfilBff(): Promise<PerfilPostulanteDto> {
  return llamarApiBff<PerfilPostulanteDto>("/api/v1/postulantes/mi-perfil", { method: "GET" });
}

export function actualizarMiPerfilBff(body: ActualizarMiPerfilRequest): Promise<PerfilPostulanteDto> {
  return llamarApiBff<PerfilPostulanteDto>("/api/v1/postulantes/mi-perfil", { method: "PUT", body });
}

export function listarPostulacionesBff(cicloId?: string | null): Promise<PostulacionDto[]> {
  return llamarApiBff<PostulacionDto[]>(rutaListarPostulaciones(cicloId), { method: "GET" });
}

export function obtenerPostulacionBff(postulacionId: string): Promise<PostulacionDto> {
  return llamarApiBff<PostulacionDto>(`/api/v1/postulaciones/${encodeURIComponent(postulacionId)}`, {
    method: "GET",
  });
}

export function crearPostulacionBff(body: CrearPostulacionRequest): Promise<PostulacionDto> {
  return llamarApiBff<PostulacionDto>("/api/v1/postulaciones", { method: "POST", body });
}

export function listarDocumentosPostulacionBff(postulacionId: string): Promise<ListaDocumentosPostulacionDto> {
  return llamarApiBff<ListaDocumentosPostulacionDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/documentos`,
    { method: "GET" }
  );
}

export function cargarDocumentoBff(
  postulacionId: string,
  documentoId: string,
  body: CargarDocumentoRequest
): Promise<CargaDocumentoResultadoDto> {
  return llamarApiBff<CargaDocumentoResultadoDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/documentos/${encodeURIComponent(documentoId)}/cargar`,
    { method: "POST", body }
  );
}

export function obtenerEnlaceDescargaDocumentoBff(
  postulacionId: string,
  documentoId: string
): Promise<EnlaceDescargaDocumentoDto> {
  return llamarApiBff<EnlaceDescargaDocumentoDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/documentos/${encodeURIComponent(documentoId)}/descarga`,
    { method: "GET" }
  );
}

export function rechazarDocumentoBff(
  postulacionId: string,
  documentoId: string,
  body: RechazarDocumentoRequest
): Promise<RechazoDocumentoResultadoDto> {
  return llamarApiBff<RechazoDocumentoResultadoDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/documentos/${encodeURIComponent(documentoId)}/rechazar`,
    { method: "POST", body }
  );
}

export function verificarElegibilidadBff(postulacionId: string): Promise<VerificacionElegibilidadResultadoDto> {
  return llamarApiBff<VerificacionElegibilidadResultadoDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/verificar`,
    { method: "POST" }
  );
}

export function anularNoElegibleBff(
  postulacionId: string,
  body: AnularNoElegibleRequest
): Promise<AnulacionNoElegibleResultadoDto> {
  return llamarApiBff<AnulacionNoElegibleResultadoDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/anular-no-elegible`,
    { method: "POST", body }
  );
}

export function retirarPostulacionBff(
  postulacionId: string,
  body: RetirarPostulacionRequest
): Promise<RetiroPostulacionResultadoDto> {
  return llamarApiBff<RetiroPostulacionResultadoDto>(
    `/api/v1/postulaciones/${encodeURIComponent(postulacionId)}/retirar`,
    { method: "POST", body }
  );
}
