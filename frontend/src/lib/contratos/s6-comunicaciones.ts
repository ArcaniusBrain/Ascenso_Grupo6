/**
 * Contratos TypeScript alineados 1-a-1 con Ascenso.S6.ComunicacionesReporteria
 * para Notificaciones y Recordatorios (RF-29, RF-30) y Consultas en tiempo real (RF-32).
 */

// ── Notificaciones y recordatorios (RF-29 · HU-29.1, HU-29.2; RF-30 · HU-30.1) ──

export type CanalNotificacionTipo = "Correo" | "Sms";

export type EstadoEnvioNotificacion = "PENDIENTE" | "ENTREGADO" | "FALLIDO";

export interface ConfiguracionNotificacionProgramaDto {
  programaId: string;
  correoActivo: boolean;
  canalesAdicionales: Array<CanalNotificacionTipo | string | number>;
  canalesActivos: Array<CanalNotificacionTipo | string | number>;
  diasAnticipacionRecordatorio: number[];
  version: number;
  actualizadoEnUtc: string | null;
}

export interface ActualizarCanalesNotificacionRequest {
  incluirCorreo: boolean;
  canalesAdicionales: CanalNotificacionTipo[];
}

export interface ActualizarRecordatoriosProgramaRequest {
  diasAnticipacion: number[];
}

export interface DestinatarioEnvioMasivoDto {
  destinatarioId: string;
  sujetoId: string;
  nombreDestinatario?: string | null;
  resultado: string;
  accionEsperada?: string | null;
}

export interface IniciarEnvioMasivoCicloRequest {
  programaId: string;
  cicloId: string;
  nombreCiclo: string;
  hito: string;
  destinatarios?: DestinatarioEnvioMasivoDto[] | null;
  loteId?: string | null;
}

export interface ResultadoEnvioMasivoDto {
  loteId: string | null;
  totalDestinatarios: number;
  enviosEncolados: number;
  omitidosPorIdempotencia: number;
}

export interface ReintentarEnviosFallidosRequest {
  programaId: string;
}

export interface ResultadoReintentoLoteDto {
  loteId: string;
  enviosReencolados: number;
}

export interface RegistroEnvioDto {
  id: string;
  programaId: string;
  destinatarioId: string;
  destinatarioDireccion: string | null;
  hito: string;
  anticipacionDias: number;
  sujetoId: string;
  canal: CanalNotificacionTipo | string | number;
  loteId: string | null;
  estado: EstadoEnvioNotificacion | string | number;
  intentos: number;
  detalleError: string | null;
  creadoEnUtc: string;
  entregadoEnUtc: string | null;
}

// ── Ciclos de S3 (GET /api/v1/ciclos) para disparar envíos masivos (HU-29.2) ──

export interface CicloResumenNotificacionDto {
  id: string;
  programaId: string;
  nombre?: string | null;
  codigoPeriodo?: string | null;
  estado?: string | null;
}

export interface ListaCiclosNotificacionDto {
  ciclos: CicloResumenNotificacionDto[];
}

// ── Consultas y mensajería en tiempo real (RF-32 · HU-32.1, HU-32.2, R30, R44) ──

export type EstadoConsulta = "ABIERTA" | "RESPONDIDA" | "CERRADA";

export type TipoSujetoConsulta = "POSTULACION" | "BECA";

export interface SujetoConsultaDto {
  tipo: TipoSujetoConsulta;
  referenciaId: string;
}

export interface MensajeConsultaDto {
  mensajeId: string;
  autorUsuarioId: string;
  autorRol: string;
  texto: string;
  enviadoEnUtc: string;
}

export interface ResumenConsultaDto {
  consultaId: string;
  autorUsuarioId: string;
  programaId: string | null;
  asunto: string;
  estado: EstadoConsulta | string;
  sujeto: SujetoConsultaDto | null;
  version: number;
  creadaEnUtc: string;
  actualizadaEnUtc: string;
  cerradaEnUtc: string | null;
}

export interface DetalleConsultaDto extends ResumenConsultaDto {
  mensajes: MensajeConsultaDto[];
}

export interface BandejaConsultasPaginadaDto {
  items: ResumenConsultaDto[];
  pagina: number;
  tamanoPagina: number;
  total: number;
}

export interface RegistrarConsultaRequest {
  asunto: string;
  mensaje: string;
  sujeto: SujetoConsultaDto | null;
  programaId?: string | null;
}

export interface ResponderConsultaRequest {
  texto: string;
  versionEsperada?: number;
}

export interface CerrarConsultaRequest {
  versionEsperada?: number;
}

export type EventoTiempoRealConsulta =
  | "ConsultaCreada"
  | "RespuestaRegistrada"
  | "ConsultaCerrada";

export interface AvisoConsultaTiempoRealDto {
  consultaId: string;
  programaId?: string | null;
  estado: EstadoConsulta | string;
  version: number;
  asunto?: string | null;
  mensaje?: MensajeConsultaDto | null;
  actualizadaEnUtc?: string | null;
  cerradaEnUtc?: string | null;
}

// ── Referencias propias para crear consulta (S3 postulaciones + S4 becas) ──

export interface PostulacionPropiaResumenDto {
  id?: string;
  postulacionId?: string;
  programaId?: string | null;
  nombrePrograma?: string | null;
  cicloNombre?: string | null;
  codigoPeriodo?: string | null;
  estado?: string | null;
}

export interface ReferenciaConsultaPropia {
  tipo: TipoSujetoConsulta;
  referenciaId: string;
  programaId: string | null;
  etiqueta: string;
  estado: string;
}
