import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { SesionSellada } from "@/lib/auth/session";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { HistorialBecasResponse } from "@/lib/contratos/s4-becas";
import type {
  BandejaConsultasPaginadaDto,
  ConfiguracionNotificacionProgramaDto,
  DetalleConsultaDto,
  PostulacionPropiaResumenDto,
  ReferenciaConsultaPropia,
  RegistroEnvioDto,
} from "@/lib/contratos/s6-comunicaciones";
import {
  combinarReferenciasPropias,
  normalizarBandejaConsultas,
} from "@/lib/comunicaciones/consultas";
import {
  normalizarCiclosNotificacion,
  type CicloNormalizadoNotificacion,
} from "@/lib/comunicaciones/notificaciones";

export async function cargarProgramasMapaServidor(): Promise<{
  programas: Array<{ id: string; nombre: string }>;
  mapaNombres: Record<string, string>;
}> {
  const res = await obtenerDelServicio<ProgramaResumenDto[]>(
    "/api/v1/programas",
    "No se pudieron cargar los programas."
  );
  if (!res.ok || !Array.isArray(res.datos)) {
    return { programas: [], mapaNombres: {} };
  }
  const programas = res.datos.map((p) => ({ id: p.id, nombre: p.nombre }));
  const mapaNombres: Record<string, string> = {};
  for (const p of programas) {
    mapaNombres[p.id] = p.nombre;
  }
  return { programas, mapaNombres };
}

export async function cargarCiclosNotificacionServidor(
  mapaProgramas: Readonly<Record<string, string>> = {}
): Promise<CicloNormalizadoNotificacion[]> {
  const res = await obtenerDelServicio<unknown>(
    "/api/v1/ciclos",
    "No se pudieron cargar los ciclos."
  );
  if (!res.ok) {
    return [];
  }
  return normalizarCiclosNotificacion(res.datos, mapaProgramas);
}

export async function cargarNotificacionesProgramaServidor(programaId: string): Promise<{
  configuracion: ConfiguracionNotificacionProgramaDto | null;
  registros: RegistroEnvioDto[];
  error: string | null;
}> {
  const [configRes, regRes] = await Promise.all([
    obtenerDelServicio<ConfiguracionNotificacionProgramaDto>(
      `/api/v1/notificaciones/programas/${encodeURIComponent(programaId)}/configuracion`,
      "No se pudo cargar la configuración de notificaciones."
    ),
    obtenerDelServicio<RegistroEnvioDto[]>(
      `/api/v1/notificaciones/registros?programaId=${encodeURIComponent(programaId)}&pagina=1&tamanoPagina=50`,
      "No se pudieron cargar los registros de envío."
    ),
  ]);

  if (!configRes.ok) {
    return { configuracion: null, registros: [], error: configRes.mensaje };
  }

  return {
    configuracion: configRes.datos,
    registros: regRes.ok && Array.isArray(regRes.datos) ? regRes.datos : [],
    error: regRes.ok ? null : regRes.mensaje,
  };
}

export async function cargarBandejaConsultasServidor(
  pagina = 1,
  tamanoPagina = 20
): Promise<{ bandeja: BandejaConsultasPaginadaDto; error: string | null }> {
  const res = await obtenerDelServicio<unknown>(
    `/api/v1/consultas?pagina=${pagina}&tamanoPagina=${tamanoPagina}`,
    "No se pudo cargar la bandeja de consultas."
  );

  if (!res.ok) {
    return {
      bandeja: { items: [], pagina, tamanoPagina, total: 0 },
      error: res.mensaje,
    };
  }

  return {
    bandeja: normalizarBandejaConsultas(res.datos, pagina, tamanoPagina),
    error: null,
  };
}

export async function cargarDetalleConsultaServidor(
  consultaId: string
): Promise<{ consulta: DetalleConsultaDto | null; status: number; error: string | null }> {
  const res = await obtenerDelServicio<DetalleConsultaDto>(
    `/api/v1/consultas/${encodeURIComponent(consultaId)}`,
    "No se pudo cargar el detalle de la consulta."
  );

  if (!res.ok) {
    return { consulta: null, status: res.status, error: res.mensaje };
  }

  return { consulta: res.datos, status: 200, error: null };
}

/**
 * Carga las referencias propias del usuario en servidor sin exponer `sesion.cedula` al navegador:
 * - POSTULANTE: GET /api/v1/postulaciones
 * - BECARIO: GET /api/v1/becas/historial?cedula={cedula} (incluidas becas Inactiva, R30)
 * Tolera 403/404/vacíos sin bloquear la pantalla.
 */
export async function cargarReferenciasPropiasServidor(
  sesion: SesionSellada
): Promise<ReferenciaConsultaPropia[]> {
  const roles = new Set(sesion.roles.map((r) => r.trim().toUpperCase()));
  const esPostulante = roles.has("POSTULANTE");
  const esBecario = roles.has("BECARIO");

  const promesaPostulaciones = esPostulante
    ? obtenerDelServicio<PostulacionPropiaResumenDto[]>(
        "/api/v1/postulaciones",
        "No se pudieron cargar tus postulaciones."
      )
    : Promise.resolve(null);

  const cedula = sesion.cedula?.trim();
  const promesaBecas =
    esBecario && cedula
      ? obtenerDelServicio<HistorialBecasResponse>(
          `/api/v1/becas/historial?cedula=${encodeURIComponent(cedula)}`,
          "No se pudieron cargar tus becas."
        )
      : Promise.resolve(null);

  const [postRes, becasRes] = await Promise.all([promesaPostulaciones, promesaBecas]);

  const postulaciones = postRes && postRes.ok && Array.isArray(postRes.datos) ? postRes.datos : [];
  const historialBecas = becasRes && becasRes.ok ? becasRes.datos : null;

  return combinarReferenciasPropias(postulaciones, historialBecas);
}
