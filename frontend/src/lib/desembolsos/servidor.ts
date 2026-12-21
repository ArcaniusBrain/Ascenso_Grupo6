import { cache } from "react";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { CalendarioDesembolsosDto } from "@/lib/contratos/s4-desembolsos";

/**
 * Calendario de una beca para la franja (escalera) y la pestaña «Desembolsos» de la misma petición: `cache` evita
 * consultarlo dos veces a S4 al pintar «Mi beca».
 */
export const cargarCalendarioServidor = cache((becaId: string) =>
  obtenerDelServicio<CalendarioDesembolsosDto>(
    `/api/v1/becas/${encodeURIComponent(becaId)}/calendario-desembolsos`,
    "No se pudo consultar los desembolsos de la beca."
  )
);
