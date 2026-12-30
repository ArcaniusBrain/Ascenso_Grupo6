import { leerSesionServidor } from "@/lib/auth/cookies";
import { obtenerConfiguracionBff } from "@/lib/config/env";
import { puedeVerPanel } from "@/lib/indicadores";

// SignalR Long Polling mantiene el JWT en el servidor y usa el mismo origen que la sesión.
async function conectar(req: Request) {
  const sesion = await leerSesionServidor();
  if (!sesion || !puedeVerPanel(sesion)) return new Response(null, { status: sesion ? 403 : 401 });
  const url = new URL(req.url);
  if (!/^\/api\/indicadores(\/negotiate)?$/.test(url.pathname)) return new Response(null, { status: 404 });
  const cfg = obtenerConfiguracionBff();
  const base = cfg.gatewayUrl || cfg.servicios.S6;
  if (!base) return new Response(null, { status: 503 });
  const ruta = url.pathname.endsWith("/negotiate") ? "/negotiate" : "";
  const destino = new URL(base + "/hubs/indicadores" + ruta);
  for (const clave of ["id", "negotiateVersion"]) {
    const valor = url.searchParams.get(clave);
    if (valor) destino.searchParams.set(clave, valor);
  }
  const res = await fetch(destino, {
    method: req.method, cache: "no-store", signal: req.signal, redirect: "error",
    headers: { Authorization: "Bearer " + sesion.accessToken,
      "Content-Type": req.headers.get("Content-Type") || "text/plain" },
    body: req.method === "POST" ? await req.arrayBuffer() : undefined,
  });
  return new Response(res.body, { status: res.status, headers: {
    "Cache-Control": "no-store", "Content-Type": res.headers.get("Content-Type") || "text/plain",
  } });
}

export const GET = conectar;
export const POST = conectar;
export const DELETE = conectar;
