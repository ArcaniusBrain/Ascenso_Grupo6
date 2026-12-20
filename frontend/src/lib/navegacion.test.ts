import { describe, expect, it } from "vitest";
import { esSeccionActiva } from "@/lib/navegacion";

describe("sección activa de la navegación", () => {
  it("marca la sección y sus páginas internas", () => {
    expect(esSeccionActiva("/becas", "/becas")).toBe(true);
    expect(esSeccionActiva("/becas/b1/linea-tiempo", "/becas")).toBe(true);
  });

  it("no confunde prefijos parecidos ni marca Inicio en otras páginas", () => {
    expect(esSeccionActiva("/becas-antiguas", "/becas")).toBe(false);
    expect(esSeccionActiva("/inicio/algo", "/inicio")).toBe(false);
  });
});
