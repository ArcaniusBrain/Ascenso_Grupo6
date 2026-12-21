import { describe, expect, it } from "vitest";
import { distribuirNavegacion, esSeccionActiva, marcaActivaMas } from "@/lib/navegacion";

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

  it("con 12 secciones (Dirección) se ven 4 en lg, 5 en xl, 7 desde 90 rem y el resto en «Más»", () => {
    const { lugares, masEnLg, masEnXl, masEnAncho } = distribuirNavegacion(12);
    expect(masEnLg && masEnXl && masEnAncho).toBe(true);
    expect(lugares.slice(0, 4).every((l) => l.enBarra === "flex")).toBe(true);
    expect(lugares[4]).toEqual({ enBarra: "hidden xl:flex", enMas: "xl:hidden" });
    expect(lugares[5]).toEqual({ enBarra: "hidden min-[90rem]:flex", enMas: "min-[90rem]:hidden" });
    expect(lugares[11]).toEqual({ enBarra: "hidden", enMas: "" });
  });

  it("«Más» se marca solo mientras la sección activa está dentro del desplegable", () => {
    expect(marcaActivaMas(2, 12).activa).toBe("");
    expect(marcaActivaMas(4, 12).activa).toBe("max-xl");
    expect(marcaActivaMas(5, 12).activa).toBe("max-min-[90rem]");
    expect(marcaActivaMas(9, 12).activa).toBe("siempre");
    expect(marcaActivaMas(-1, 12).activa).toBe("");
  });

  it("con 7 secciones «Más» solo aparece por debajo de 90 rem", () => {
    const { masEnLg, masEnXl, masEnAncho } = distribuirNavegacion(7);
    expect(masEnLg && masEnXl).toBe(true);
    expect(masEnAncho).toBe(false);
  });
});
