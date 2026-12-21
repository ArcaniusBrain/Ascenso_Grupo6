import { describe, expect, it } from "vitest";
import { distribuirNavegacion, esSeccionActiva } from "@/lib/navegacion";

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

describe("ítem «Más» de la barra", () => {
  it("con pocas secciones no hay «Más»", () => {
    const { lugares, masEnLg, masEnXl } = distribuirNavegacion(4);
    expect(masEnLg).toBe(false);
    expect(masEnXl).toBe(false);
    expect(lugares.every((l) => l.enMas === null)).toBe(true);
  });

  it("con 12 secciones (Dirección) se ven 5 en lg, 7 en xl y el resto en «Más»", () => {
    const { lugares, masEnLg, masEnXl } = distribuirNavegacion(12);
    expect(masEnLg && masEnXl).toBe(true);
    expect(lugares.slice(0, 5).every((l) => l.enBarra === "flex")).toBe(true);
    expect(lugares[5]).toEqual({ enBarra: "hidden xl:flex", enMas: "xl:hidden" });
    expect(lugares[11]).toEqual({ enBarra: "hidden", enMas: "" });
  });

  it("con 7 secciones «Más» solo aparece entre lg y xl", () => {
    const { masEnLg, masEnXl } = distribuirNavegacion(7);
    expect(masEnLg).toBe(true);
    expect(masEnXl).toBe(false);
  });
});
