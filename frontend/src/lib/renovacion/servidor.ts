import { cache } from "react";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { RenovacionBecaDto } from "@/lib/contratos/s4-renovacion";

/**
 * `GET /api/v1/becas/{becaId}/renovacion` una sola vez por petición: lo usan el aviso de «Mi beca» y la sección
 * «Renovación» de la misma página.
 */
export const cargarRenovacionBeca = cache((becaId: string) =>
  obtenerDelServicio<RenovacionBecaDto>(
    `/api/v1/becas/${encodeURIComponent(becaId)}/renovacion`,
    "No se pudo consultar la renovación de la beca."
  )
);
