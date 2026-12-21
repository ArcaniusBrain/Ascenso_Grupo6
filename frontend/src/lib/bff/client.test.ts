import { afterEach, describe, expect, it, vi } from "vitest";
import { descargarArchivoBff, ErrorApiAscenso, extraerNombreArchivo } from "@/lib/bff/client";

describe("nombre del archivo descargado (design D6)", () => {
  it("prefiere filename* (RFC 5987) y decodifica las tildes", () => {
    expect(
      extraerNombreArchivo("attachment; filename=estado-financiero-n.csv; filename*=UTF-8''estado-financiero-%C3%B1.csv")
    ).toBe("estado-financiero-ñ.csv");
  });

  it("usa filename entre comillas o sin ellas", () => {
    expect(extraerNombreArchivo('attachment; filename="x.csv"')).toBe("x.csv");
    expect(extraerNombreArchivo("attachment; filename=auditoria.json")).toBe("auditoria.json");
  });

  it("sin cabecera no inventa un nombre", () => {
    expect(extraerNombreArchivo(null)).toBeNull();
    expect(extraerNombreArchivo("attachment")).toBeNull();
  });
});

describe("descargarArchivoBff", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("un 409 lanza ErrorApiAscenso con el detail del servicio tal cual", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn(async () =>
        new Response(JSON.stringify({ status: 409, detail: "La exportación se está generando.", code: "EXPORTACION_NO_LISTA" }), {
          status: 409,
          headers: { "Content-Type": "application/problem+json" },
        })
      )
    );

    const error = await descargarArchivoBff("/api/v1/reportes/auditoria/exportaciones/e1/archivo").catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ErrorApiAscenso);
    expect((error as ErrorApiAscenso).message).toBe("La exportación se está generando.");
    expect((error as ErrorApiAscenso).status).toBe(409);
    expect((error as ErrorApiAscenso).code).toBe("EXPORTACION_NO_LISTA");
  });

  it("devuelve los bytes y, sin Content-Disposition, el nombre del DTO", async () => {
    const llamada = vi.fn(async () => new Response(new Uint8Array([0xef, 0xbb, 0xbf, 0x41]), { status: 200 }));
    vi.stubGlobal("fetch", llamada);

    const archivo = await descargarArchivoBff("/api/v1/reportes/financiero/exportaciones/e1/archivo", "estado.csv");

    expect(llamada).toHaveBeenCalledWith(
      "/api/bff/api/v1/reportes/financiero/exportaciones/e1/archivo",
      expect.objectContaining({ method: "GET", credentials: "same-origin" })
    );
    expect(archivo.nombreArchivo).toBe("estado.csv");
    expect([...new Uint8Array(await archivo.blob.arrayBuffer())]).toEqual([0xef, 0xbb, 0xbf, 0x41]);
  });
});
