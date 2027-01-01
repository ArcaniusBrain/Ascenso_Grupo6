import { afterEach, expect, it, vi } from "vitest";
import { DELETE, GET, POST } from "@/app/api/indicadores/[[...hub]]/route";
const sesion = vi.hoisted(() => vi.fn());
vi.mock("@/lib/auth/cookies", () => ({ leerSesionServidor: sesion }));
vi.mock("@/lib/config/env", () => ({ obtenerConfiguracionBff: () => ({ gatewayUrl: "https://gateway.test" }) }));
afterEach(() => { vi.unstubAllGlobals(); });

it("negocia con el JWT sellado y no reenvía credenciales del navegador", async () => {
  sesion.mockResolvedValue({ roles: ["DIRECCION"], segundoFactorVerificado: true,
    permisos: ["reportes.institucional"], accessToken: "jwt-servidor" });
  const backend = vi.fn<(url: URL, init: RequestInit) => Promise<Response>>().mockResolvedValue(new Response("{}"));
  vi.stubGlobal("fetch", backend);
  const respuesta = await POST(new Request("https://app.test/api/indicadores/negotiate?negotiateVersion=1&access_token=intruso",
    { method: "POST", headers: { Authorization: "Bearer intruso" } }));
  const [ruta, opciones] = backend.mock.calls[0];
  expect(String(ruta)).toBe("https://gateway.test/hubs/indicadores/negotiate?negotiateVersion=1");
  expect(new Headers(opciones.headers).get("Authorization")).toBe("Bearer jwt-servidor");
  expect(await respuesta.text()).toBe("{}");
});

it("conserva el identificador de Long Polling y permite terminar la conexión sin reenviar el token del navegador", async () => {
  sesion.mockResolvedValue({ roles: ["DIRECCION"], segundoFactorVerificado: true,
    permisos: ["reportes.institucional"], accessToken: "jwt-servidor" });
  const backend = vi.fn<(url: URL, init: RequestInit) => Promise<Response>>()
    .mockResolvedValueOnce(new Response("evento"))
    .mockResolvedValueOnce(new Response(null, { status: 204 }));
  vi.stubGlobal("fetch", backend);
  const url = "https://app.test/api/indicadores?id=abc&access_token=ignorado";
  const lectura = await GET(new Request(url));
  expect(await lectura.text()).toBe("evento");
  expect(lectura.headers.get("Cache-Control")).toBe("no-store");
  expect((await DELETE(new Request(url, { method: "DELETE" }))).status).toBe(204);
  expect(backend.mock.calls.map(([, init]) => init.method)).toEqual(["GET", "DELETE"]);
  for (const [destino, opciones] of backend.mock.calls) {
    expect(String(destino)).toBe("https://gateway.test/hubs/indicadores?id=abc");
    expect(new Headers(opciones.headers).get("Authorization")).toBe("Bearer jwt-servidor");
  }
});

it("rechaza una sesión sin MFA antes de contactar al hub", async () => {
  sesion.mockResolvedValue({ roles: ["DIRECCION"], segundoFactorVerificado: false });
  const backend = vi.fn();
  vi.stubGlobal("fetch", backend);
  expect((await POST(new Request("https://app.test/api/indicadores/negotiate"))).status).toBe(403);
  expect(backend).not.toHaveBeenCalled();
});
