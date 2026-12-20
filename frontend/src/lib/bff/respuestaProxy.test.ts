import { describe, expect, it } from "vitest";
import { leerRespuestaBackend, respuestaParaNavegador } from "@/lib/bff/respuestaProxy";

const BOM = [0xef, 0xbb, 0xbf];

function csvConMarca(texto: string): Uint8Array<ArrayBuffer> {
  return new Uint8Array([...BOM, ...new TextEncoder().encode(texto)]);
}

describe("respuesta del BFF sin alterar los archivos (hueco H1)", () => {
  it("un CSV con la marca UTF-8 llega al navegador con sus tres primeros bytes y su nombre", async () => {
    const servicio = new Response(csvConMarca("Programa;Disponible\nBecas Ingeniería;12000\n"), {
      status: 200,
      headers: {
        "Content-Type": "text/csv; charset=utf-8",
        "Content-Disposition": "attachment; filename=estado-financiero.csv; filename*=UTF-8''estado-financiero.csv",
      },
    });

    const leida = await leerRespuestaBackend(servicio);
    const navegador = respuestaParaNavegador(leida);
    const bytes = new Uint8Array(await navegador.arrayBuffer());

    expect([...bytes.slice(0, 3)]).toEqual(BOM);
    expect(new TextDecoder("utf-8", { ignoreBOM: true }).decode(bytes.slice(3))).toContain("Becas Ingeniería");
    expect(navegador.headers.get("content-type")).toBe("text/csv; charset=utf-8");
    expect(navegador.headers.get("content-disposition")).toBe(
      "attachment; filename=estado-financiero.csv; filename*=UTF-8''estado-financiero.csv"
    );
  });

  it("agrega Cache-Control: no-store y no reenvía Set-Cookie ni otras cabeceras del servicio", async () => {
    const servicio = new Response("{}", {
      status: 200,
      headers: {
        "Content-Type": "application/json; charset=utf-8",
        "Set-Cookie": "sesion-servicio=1",
        "X-Interna": "s6",
      },
    });

    const navegador = respuestaParaNavegador(await leerRespuestaBackend(servicio));

    expect(navegador.headers.get("cache-control")).toBe("no-store");
    expect(navegador.headers.get("set-cookie")).toBeNull();
    expect(navegador.headers.get("x-interna")).toBeNull();
    expect(navegador.headers.get("content-disposition")).toBeNull();
  });

  it("un JSON se sigue leyendo en bodyText, con tildes y sin la marca", async () => {
    const servicio = new Response(
      new Uint8Array([...BOM, ...new TextEncoder().encode('{"detail":"La exportación se está generando."}')]),
      { status: 409, headers: { "Content-Type": "application/problem+json" } }
    );

    const leida = await leerRespuestaBackend(servicio);

    expect(leida.ok).toBe(false);
    expect(leida.status).toBe(409);
    expect(JSON.parse(leida.bodyText)).toEqual({ detail: "La exportación se está generando." });
    expect(leida.contentDisposition).toBeUndefined();
  });

  it("sin Content-Type del servicio usa JSON y conserva el estado", async () => {
    const servicio = new Response(new Uint8Array([0x5b, 0x5d]), { status: 200 });
    servicio.headers.delete("content-type");

    const leida = await leerRespuestaBackend(servicio);
    const navegador = respuestaParaNavegador(leida);

    expect(leida.contentType).toBe("application/json; charset=utf-8");
    expect(navegador.status).toBe(200);
    expect(await navegador.text()).toBe("[]");
  });

  it("una respuesta armada en el BFF, sin bytes, envía su texto", async () => {
    const navegador = respuestaParaNavegador({
      status: 401,
      ok: false,
      contentType: "application/problem+json; charset=utf-8",
      bodyText: '{"detail":"Tu sesión expiró o no has iniciado sesión."}',
    });

    expect(navegador.status).toBe(401);
    expect(JSON.parse(await navegador.text()).detail).toBe("Tu sesión expiró o no has iniciado sesión.");
  });
});
