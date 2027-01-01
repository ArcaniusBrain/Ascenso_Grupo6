import { afterEach, describe, expect, it, vi } from "vitest";
import { crearSesionSellada } from "@/lib/auth/session";
import { llamarBackendDesdeBff } from "./proxy";

const programa = "00000000-0000-0000-0000-000000000001";
const usuarioId = "00000000-0000-0000-0000-000000000002";
const ana = "00000000-0000-0000-0000-000000000003";
const sesion = crearSesionSellada({
  usuarioId, roles: ["COORDINADOR"], programasAsignados: [programa], permisos: ["programas.gestionar"],
  correo: "carlos@example.org", nombreCompleto: "Carlos", segundoFactorVerificado: true,
  accessToken: "token", selloSeguridad: "s", expiraEnUtc: "2099-01-01T00:00:00Z",
});
const ruta = `/api/v1/evaluaciones/programas/${programa}/comite`;

describe("HU-06.1 — comité por BFF", () => {
  afterEach(() => { vi.unstubAllGlobals(); vi.unstubAllEnvs(); });

  it("E1 y E7 acredita únicamente candidatos devueltos por S1, sin confiar en el formulario", async () => {
    vi.stubEnv("ASCENSO_GATEWAY_URL", "http://localhost");
    vi.stubEnv("ASCENSO_COMITE_BFF_KEY", "a".repeat(32));
    const fetchMock = vi.fn().mockResolvedValueOnce(Response.json({
      identidad: "directorio-sellado-por-S1", firma: "firma-de-S1",
    })).mockResolvedValueOnce(Response.json({}, { status: 201 }));
    vi.stubGlobal("fetch", fetchMock);
    const respuesta = await llamarBackendDesdeBff({ ruta, method: "POST", sesionExplicita: sesion,
      body: { miembros: [{ usuarioId: ana, nombre: "Otro" }, { usuarioId, nombre: "Carlos" }] } });
    expect(respuesta.status).toBe(201);
    expect(fetchMock.mock.calls[0][0]).toContain("/usuarios/evaluadores/");
    const headers = fetchMock.mock.calls[1][1].headers;
    expect(headers.get("X-Comite-Identidad")).toBe("directorio-sellado-por-S1");
    expect(headers.get("X-Comite-Firma")).toBe("firma-de-S1");
    expect(headers.get("Authorization")).toBe("Bearer token");
    expect(fetchMock.mock.calls[0][1].headers.get("X-Comite-Contenido")).toHaveLength(64);
  });

  it("HU-06.2 exige el directorio firmado al asignar y conserva token y versión", async () => {
    vi.stubEnv("ASCENSO_GATEWAY_URL", "http://localhost");
    vi.stubEnv("ASCENSO_COMITE_BFF_KEY", "a".repeat(32));
    const fetchMock = vi.fn().mockResolvedValueOnce(Response.json({ identidad: "s1", firma: "firma" }))
      .mockResolvedValueOnce(Response.json({ version: 4 }));
    vi.stubGlobal("fetch", fetchMock);
    const body = { evaluadores: [ana], autorizarExcepcion: true, version: 3 };
    await llamarBackendDesdeBff({ ruta: ruta.replace("comite", "asignaciones/" + ana),
      method: "PUT", sesionExplicita: sesion, body });
    expect(fetchMock.mock.calls[0][1].headers.get("X-Comite-Metodo")).toBe("PUT");
    expect(fetchMock.mock.calls[1][1].headers.get("X-Comite-Firma")).toBe("firma");
    expect(fetchMock.mock.calls[1][1].body).toBe(JSON.stringify(body));
  });

  it("E6 bloquea sesiones sin programa, rol o segundo factor antes de consultar", async () => {
    vi.stubEnv("ASCENSO_GATEWAY_URL", "http://localhost");
    vi.stubEnv("ASCENSO_COMITE_BFF_KEY", "a".repeat(32));
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    for (const cambio of [{ programasAsignados: [] }, { permisos: [] }, { roles: ["FINANZAS"] }, { segundoFactorVerificado: false }]) {
      const resultado = await llamarBackendDesdeBff({ ruta, sesionExplicita: { ...sesion, ...cambio } });
      expect(resultado.status).toBe(403);
    }
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
