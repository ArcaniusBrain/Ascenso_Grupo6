import { afterEach, describe, expect, it, vi } from "vitest";
import {
  anularNoElegibleBff,
  cargarDocumentoBff,
  crearPostulacionBff,
  listarRetirosCicloBff,
  obtenerEnlaceDescargaDocumentoBff,
  rechazarDocumentoBff,
  retirarPostulacionBff,
  rutaListarCiclos,
  rutaListarPostulaciones,
  rutaVentanaCiclo,
  verificarElegibilidadBff,
} from "@/lib/contratos/s3";

afterEach(() => {
  vi.restoreAllMocks();
});

describe("contratos S3 — construcción de rutas BFF sin /internal/* (ADR-28)", () => {
  it("construye rutas públicas /api/v1/* con parámetros codificados", () => {
    expect(rutaListarCiclos({ soloPublicados: true })).toBe("/api/v1/ciclos?soloPublicados=true");
    expect(rutaListarCiclos({ programaId: "prog-1", codigoPeriodo: "2026-2", soloPublicados: false })).toBe(
      "/api/v1/ciclos?programaId=prog-1&codigoPeriodo=2026-2&soloPublicados=false"
    );
    expect(rutaVentanaCiclo("ciclo-1", "uni-9")).toBe("/api/v1/ciclos/ciclo-1/ventana?universidadId=uni-9");
    expect(rutaVentanaCiclo("ciclo-1")).toBe("/api/v1/ciclos/ciclo-1/ventana");
    expect(rutaListarPostulaciones("ciclo-1")).toBe("/api/v1/postulaciones?cicloId=ciclo-1");
    expect(rutaListarPostulaciones()).toBe("/api/v1/postulaciones");
  });

  it("envía llamadas cliente exclusivamente a través de /api/bff/api/v1/*", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      text: async () => JSON.stringify({ ok: true }),
    });
    vi.stubGlobal("fetch", fetchMock);

    await crearPostulacionBff({ cicloId: "ciclo-1" });
    await cargarDocumentoBff("post-1", "doc-1", {
      nombreArchivoOriginal: "cedula.pdf",
      tipoMime: "application/pdf",
      contenidoBase64: "JVBERi0=",
    });
    await obtenerEnlaceDescargaDocumentoBff("post-1", "doc-1");
    await rechazarDocumentoBff("post-1", "doc-1", {
      motivo: "Ilegible",
      fechaLimiteResubida: "2026-09-10",
    });
    await verificarElegibilidadBff("post-1");
    await anularNoElegibleBff("post-1", { justificacion: "Excepción aprobada" });
    await retirarPostulacionBff("post-1", { confirmado: true });
    await listarRetirosCicloBff("ciclo-1");

    const urls = fetchMock.mock.calls.map(([url]) => String(url));
    expect(urls).toEqual([
      "/api/bff/api/v1/postulaciones",
      "/api/bff/api/v1/postulaciones/post-1/documentos/doc-1/cargar",
      "/api/bff/api/v1/postulaciones/post-1/documentos/doc-1/descarga",
      "/api/bff/api/v1/postulaciones/post-1/documentos/doc-1/rechazar",
      "/api/bff/api/v1/postulaciones/post-1/verificar",
      "/api/bff/api/v1/postulaciones/post-1/anular-no-elegible",
      "/api/bff/api/v1/postulaciones/post-1/retirar",
      "/api/bff/api/v1/ciclos/ciclo-1/retiros",
    ]);
    expect(urls.every((u) => u.startsWith("/api/bff/api/v1/") && !u.includes("/internal/"))).toBe(true);
  });

  it("propaga el mensaje exacto de bloqueo por doble beneficio (HU-01.2, R39)", async () => {
    const mensajeBloqueo =
      "Ya tienes una beca activa en el periodo 2026-2. Este programa no permite acumular becas.";
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: false,
        status: 409,
        text: async () =>
          JSON.stringify({
            title: "Doble beneficio",
            detail: mensajeBloqueo,
            code: "DOBLE_BENEFICIO",
          }),
      })
    );

    await expect(crearPostulacionBff({ cicloId: "ciclo-1" })).rejects.toThrow(mensajeBloqueo);
  });
});
