import { leerSesionServidor } from "@/lib/auth/cookies";
import { resolverNegociacionTiempoReal } from "@/lib/comunicaciones/negociacionTiempoReal";

/**
 * Negociación BFF para el canal SignalR (/hubs/comunicaciones, ADR-28 §4).
 * Verifica la cookie HttpOnly en servidor y nunca expone el JWT principal al navegador.
 */
export async function GET() {
  const sesion = await leerSesionServidor();
  const resultado = await resolverNegociacionTiempoReal(sesion, {
    wsHubUrl: process.env.ASCENSO_WS_HUB_URL ?? null,
    wsTokenUrl: process.env.ASCENSO_WS_TOKEN_URL ?? null,
  });

  return new Response(JSON.stringify(resultado.body), {
    status: resultado.status,
    headers: {
      "Content-Type":
        resultado.status === 200
          ? "application/json; charset=utf-8"
          : "application/problem+json; charset=utf-8",
      "Cache-Control": "no-store",
    },
  });
}
