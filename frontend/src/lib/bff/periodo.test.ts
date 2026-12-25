import { beforeEach, describe, expect, it, vi } from "vitest";

const llamarBackendDesdeBffMock = vi.fn();

vi.mock("@/lib/bff/proxy", () => ({
  llamarBackendDesdeBff: (...args: unknown[]) => llamarBackendDesdeBffMock(...args),
}));

import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";

describe("cargarListaPeriodosServidor", () => {
  beforeEach(() => {
    llamarBackendDesdeBffMock.mockReset();
  });

  it("devuelve la lista completa cuando GET /api/v1/periodos responde 200", async () => {
    llamarBackendDesdeBffMock.mockResolvedValueOnce({
      status: 200,
      ok: true,
      contentType: "application/json",
      bodyText: JSON.stringify({
        calendarioId: "20000000-0000-4000-8000-000000000001",
        version: 3,
        periodoActual: "2026-2",
        mensaje: null,
        periodos: [{ codigo: "2026-2", estado: "ABIERTO", esActual: true, registradoEnUtc: "2026-09-01T00:00:00Z" }],
      }),
    });

    const resultado = await cargarListaPeriodosServidor();

    expect(llamarBackendDesdeBffMock).toHaveBeenCalledTimes(1);
    expect(llamarBackendDesdeBffMock).toHaveBeenCalledWith({ ruta: "/api/v1/periodos" });
    expect(resultado?.periodoActual).toBe("2026-2");
    expect(resultado?.periodos).toHaveLength(1);
  });

  it("cae a GET /api/v1/periodos/actual cuando /api/v1/periodos devuelve 403 (BECARIO o POSTULANTE)", async () => {
    llamarBackendDesdeBffMock
      .mockResolvedValueOnce({
        status: 403,
        ok: false,
        contentType: "application/problem+json",
        bodyText: JSON.stringify({ status: 403, code: "ACCESO_DENEGADO_CALENDARIO" }),
      })
      .mockResolvedValueOnce({
        status: 200,
        ok: true,
        contentType: "application/json",
        bodyText: JSON.stringify({
          calendarioId: "20000000-0000-4000-8000-000000000001",
          codigoPeriodoActual: "2026-2",
        }),
      });

    const resultado = await cargarListaPeriodosServidor();

    expect(llamarBackendDesdeBffMock).toHaveBeenCalledTimes(2);
    expect(llamarBackendDesdeBffMock).toHaveBeenNthCalledWith(2, { ruta: "/api/v1/periodos/actual" });
    expect(resultado).toEqual({
      calendarioId: "20000000-0000-4000-8000-000000000001",
      version: 0,
      periodoActual: "2026-2",
      mensaje: null,
      periodos: [],
    });
  });

  it("devuelve null sin consultar /actual cuando /api/v1/periodos falla con 503", async () => {
    llamarBackendDesdeBffMock.mockResolvedValueOnce({
      status: 503,
      ok: false,
      contentType: "application/problem+json",
      bodyText: "{}",
    });

    const resultado = await cargarListaPeriodosServidor();

    expect(llamarBackendDesdeBffMock).toHaveBeenCalledTimes(1);
    expect(resultado).toBeNull();
  });
});
