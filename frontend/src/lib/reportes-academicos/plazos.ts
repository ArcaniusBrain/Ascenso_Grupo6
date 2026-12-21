import type { PlazoReporteDto } from "@/lib/contratos/s5-reportes-academicos";
import { formatearFechaCorta } from "@/lib/formato";
import type { FalloServicio } from "@/lib/reportes-academicos/respuestas";

/**
 * Estado de la superficie «Fecha límite de reportes» (design D4):
 * - `registrado`: la fecha en solo lectura, con «, 23:59 (UTC-4)»; S5 no ofrece modificarla;
 * - `sinPlazo` (`404` `PLAZO_NO_ENCONTRADO`): el mensaje de S5 y el formulario para registrarla (HU-24.1 E7);
 * - `error` (`403` u otro): el mensaje de S5 sin datos ni formulario.
 */
/** Fecha límite de reportes: vale hasta las 23:59 de ese día en UTC-4 (R20, HU-24.1 E8). */
export function formatearFechaLimite(fecha: string): string {
  return `${formatearFechaCorta(fecha)}, 23:59 (UTC-4)`;
}

export type EstadoPlazo =
  | { tipo: "registrado"; fechaLimite: string; texto: string }
  | { tipo: "sinPlazo"; mensaje: string }
  | { tipo: "error"; mensaje: string };

export function interpretarPlazo(resultado: { ok: true; datos: PlazoReporteDto } | ({ ok: false } & FalloServicio)): EstadoPlazo {
  if (resultado.ok) {
    return {
      tipo: "registrado",
      fechaLimite: resultado.datos.fechaLimite,
      texto: formatearFechaLimite(resultado.datos.fechaLimite),
    };
  }
  if (resultado.status === 404) {
    return { tipo: "sinPlazo", mensaje: resultado.mensaje };
  }
  return { tipo: "error", mensaje: resultado.mensaje };
}

/**
 * Tras un registro fallido: un `409` (otra persona la registró antes) se muestra tal cual y obliga a volver a consultar
 * para ver la fecha vigente; los demás errores se muestran y se conserva lo escrito.
 */
export function trasRegistroFallido(fallo: FalloServicio): { mensaje: string; volverAConsultar: boolean } {
  return { mensaje: fallo.mensaje, volverAConsultar: fallo.status === 409 };
}

/** Ruta de consulta de la fecha límite de un programa y un periodo. */
export function rutaPlazo(programaId: string, codigoPeriodo: string): string {
  const q = new URLSearchParams({ programaId, codigoPeriodo });
  return `/api/v1/seguimiento/plazos-reporte?${q.toString()}`;
}

/** Ruta de alertas con los filtros opcionales de programa y periodo. */
export function rutaAlertas(
  tipo: "alertas-entrega-tardia" | "alertas-matricula-no-reconocida",
  filtros: { programaId?: string; periodo?: string }
): string {
  const q = new URLSearchParams();
  if (filtros.programaId) {
    q.set("programaId", filtros.programaId);
  }
  if (filtros.periodo) {
    q.set("periodo", filtros.periodo);
  }
  const consulta = q.toString();
  return `/api/v1/seguimiento/${tipo}${consulta ? `?${consulta}` : ""}`;
}
