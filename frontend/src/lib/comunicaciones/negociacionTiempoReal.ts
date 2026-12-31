import type { SesionSellada } from "@/lib/auth/session";

export type NegociacionTiempoRealResponse =
  | {
      disponible: true;
      urlHub: string;
      tokenCorto: string;
      expiraEnUtc: string;
    }
  | {
      disponible: false;
      motivo: string;
    };

export interface OpcionesNegociacionTiempoReal {
  wsHubUrl?: string | null;
  wsTokenUrl?: string | null;
  fetchImpl?: typeof fetch;
}

/**
 * Resuelve la negociación de tiempo real desde el BFF respetando ADR-28:
 * - Nunca devuelve el `accessToken` principal de `ascenso_session` al navegador.
 * - Solo entrega un token efímero si existe un emisor dedicado configurado en el entorno.
 * - En caso contrario responde `disponible: false` para degradación limpia.
 */
export async function resolverNegociacionTiempoReal(
  sesion: SesionSellada | null,
  opciones: OpcionesNegociacionTiempoReal = {}
): Promise<{ status: number; body: NegociacionTiempoRealResponse | { status: number; title: string; detail: string; code: string } }> {
  if (!sesion) {
    return {
      status: 401,
      body: {
        status: 401,
        title: "No autenticado",
        detail: "Tu sesión expiró o no has iniciado sesión.",
        code: "NO_AUTENTICADO",
      },
    };
  }

  const wsHubUrl = opciones.wsHubUrl?.trim() ?? "";
  const wsTokenUrl = opciones.wsTokenUrl?.trim() ?? "";

  if (!wsHubUrl || !wsTokenUrl) {
    return {
      status: 200,
      body: {
        disponible: false,
        motivo: "CANAL_TIEMPO_REAL_NO_CONFIGURADO",
      },
    };
  }

  const fetchFn = opciones.fetchImpl ?? fetch;
  try {
    const resp = await fetchFn(wsTokenUrl, {
      method: "POST",
      headers: {
        Accept: "application/json",
        Authorization: `Bearer ${sesion.accessToken}`,
        "X-Actor-Usuario-Id": sesion.usuarioId,
      },
      cache: "no-store",
      signal: AbortSignal.timeout(5000),
    });

    if (!resp.ok) {
      return {
        status: 200,
        body: {
          disponible: false,
          motivo: "EMISOR_TOKEN_NO_DISPONIBLE",
        },
      };
    }

    const datos = (await resp.json()) as {
      tokenCorto?: string;
      accessToken?: string;
      expiraEnUtc?: string;
    };
    const tokenCorto = datos.tokenCorto ?? datos.accessToken ?? "";
    if (!tokenCorto || tokenCorto === sesion.accessToken) {
      return {
        status: 200,
        body: {
          disponible: false,
          motivo: "TOKEN_EFIMERO_INVALIDO",
        },
      };
    }

    return {
      status: 200,
      body: {
        disponible: true,
        urlHub: wsHubUrl,
        tokenCorto,
        expiraEnUtc: datos.expiraEnUtc ?? new Date(Date.now() + 60_000).toISOString(),
      },
    };
  } catch {
    return {
      status: 200,
      body: {
        disponible: false,
        motivo: "EMISOR_TOKEN_NO_DISPONIBLE",
      },
    };
  }
}
