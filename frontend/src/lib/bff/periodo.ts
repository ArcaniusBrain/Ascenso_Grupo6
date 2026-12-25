import { llamarBackendDesdeBff } from "@/lib/bff/proxy";
import type { ListaPeriodosDto, PeriodoActualDto } from "@/lib/contratos/s2";

/**
 * Consulta no bloqueante del listado de periodos desde S2 para mostrar el periodo actual
 * en la barra de navegación y poblar selectores en las vistas de gestión.
 * Si el rol no es personal interno (403 en /api/v1/periodos, ej. BECARIO o POSTULANTE),
 * consulta /api/v1/periodos/actual para mostrar únicamente el periodo vigente (Figma 09).
 */
export async function cargarListaPeriodosServidor(): Promise<ListaPeriodosDto | null> {
  const resp = await llamarBackendDesdeBff({ ruta: "/api/v1/periodos" });
  if (resp.ok && resp.bodyText) {
    try {
      return JSON.parse(resp.bodyText) as ListaPeriodosDto;
    } catch {
      return null;
    }
  }

  if (resp.status !== 403) {
    return null;
  }

  const respActual = await llamarBackendDesdeBff({ ruta: "/api/v1/periodos/actual" });
  if (!respActual.ok || !respActual.bodyText) {
    return null;
  }

  try {
    const actual = JSON.parse(respActual.bodyText) as PeriodoActualDto;
    return {
      calendarioId: actual.calendarioId,
      version: 0,
      periodoActual: actual.codigoPeriodoActual,
      mensaje: null,
      periodos: [],
    };
  } catch {
    return null;
  }
}
