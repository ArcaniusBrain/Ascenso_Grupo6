import { llamarApiBff } from "@/lib/bff/client";
import type { NegociacionTiempoRealResponse } from "@/lib/comunicaciones/negociacionTiempoReal";
import { normalizarBandejaConsultas } from "@/lib/comunicaciones/consultas";
import type {
  ActualizarCanalesNotificacionRequest,
  ActualizarRecordatoriosProgramaRequest,
  BandejaConsultasPaginadaDto,
  CerrarConsultaRequest,
  ConfiguracionNotificacionProgramaDto,
  DetalleConsultaDto,
  EstadoEnvioNotificacion,
  IniciarEnvioMasivoCicloRequest,
  RegistrarConsultaRequest,
  RegistroEnvioDto,
  ReintentarEnviosFallidosRequest,
  ResponderConsultaRequest,
  ResultadoEnvioMasivoDto,
  ResultadoReintentoLoteDto,
} from "@/lib/contratos/s6-comunicaciones";

// ── Notificaciones y recordatorios (RF-29, RF-30) ──

export function obtenerConfiguracionNotificaciones(programaId: string) {
  return llamarApiBff<ConfiguracionNotificacionProgramaDto>(
    `/api/v1/notificaciones/programas/${encodeURIComponent(programaId)}/configuracion`
  );
}

export function actualizarCanalesNotificacion(
  programaId: string,
  body: ActualizarCanalesNotificacionRequest
) {
  return llamarApiBff<ConfiguracionNotificacionProgramaDto>(
    `/api/v1/notificaciones/programas/${encodeURIComponent(programaId)}/configuracion/canales`,
    { method: "PUT", body }
  );
}

export function actualizarRecordatoriosPrograma(
  programaId: string,
  body: ActualizarRecordatoriosProgramaRequest
) {
  return llamarApiBff<ConfiguracionNotificacionProgramaDto>(
    `/api/v1/notificaciones/programas/${encodeURIComponent(programaId)}/configuracion/recordatorios`,
    { method: "PUT", body }
  );
}

export function iniciarEnvioMasivoCiclo(body: IniciarEnvioMasivoCicloRequest) {
  return llamarApiBff<ResultadoEnvioMasivoDto>("/api/v1/notificaciones/envios-masivos", {
    method: "POST",
    body,
  });
}

export function reintentarEnviosFallidosLote(
  loteId: string,
  body: ReintentarEnviosFallidosRequest
) {
  return llamarApiBff<ResultadoReintentoLoteDto>(
    `/api/v1/notificaciones/envios-masivos/${encodeURIComponent(loteId)}/reintentar-fallidos`,
    { method: "POST", body }
  );
}

export function consultarRegistrosEnvio(filtros: {
  programaId: string;
  estado?: EstadoEnvioNotificacion | "";
  loteId?: string;
  hito?: string;
  pagina?: number;
  tamanoPagina?: number;
}) {
  const params = new URLSearchParams();
  params.set("programaId", filtros.programaId);
  if (filtros.estado) {
    params.set("estado", filtros.estado);
  }
  if (filtros.loteId?.trim()) {
    params.set("loteId", filtros.loteId.trim());
  }
  if (filtros.hito?.trim()) {
    params.set("hito", filtros.hito.trim());
  }
  params.set("pagina", String(filtros.pagina ?? 1));
  params.set("tamanoPagina", String(filtros.tamanoPagina ?? 50));

  return llamarApiBff<RegistroEnvioDto[]>(`/api/v1/notificaciones/registros?${params.toString()}`);
}

// ── Consultas y tiempo real (RF-32) ──

export async function listarConsultas(pagina = 1, tamanoPagina = 20): Promise<BandejaConsultasPaginadaDto> {
  const datos = await llamarApiBff<unknown>(
    `/api/v1/consultas?pagina=${pagina}&tamanoPagina=${tamanoPagina}`
  );
  return normalizarBandejaConsultas(datos, pagina, tamanoPagina);
}

export function registrarConsulta(body: RegistrarConsultaRequest) {
  return llamarApiBff<DetalleConsultaDto>("/api/v1/consultas", {
    method: "POST",
    body,
  });
}

export function obtenerDetalleConsulta(consultaId: string) {
  return llamarApiBff<DetalleConsultaDto>(
    `/api/v1/consultas/${encodeURIComponent(consultaId)}`
  );
}

export function responderConsulta(consultaId: string, body: ResponderConsultaRequest) {
  return llamarApiBff<DetalleConsultaDto>(
    `/api/v1/consultas/${encodeURIComponent(consultaId)}/responder`,
    { method: "POST", body }
  );
}

export function cerrarConsulta(consultaId: string, body: CerrarConsultaRequest) {
  return llamarApiBff<DetalleConsultaDto>(
    `/api/v1/consultas/${encodeURIComponent(consultaId)}/cerrar`,
    { method: "POST", body }
  );
}

export function negociarTiempoRealBff() {
  return llamarApiBff<NegociacionTiempoRealResponse>("/api/auth/tiempo-real");
}
