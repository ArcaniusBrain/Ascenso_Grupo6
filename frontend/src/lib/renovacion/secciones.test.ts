import { describe, expect, it } from "vitest";
import { entradasVisibles, pestanasVisibles } from "@/lib/becas/pestanas";
import { SECCIONES_BECA } from "@/lib/becas/secciones";
import { filtrarNavegacionPorRoles } from "@/lib/navegacion";

const pestanas = (roles: string[]) => pestanasVisibles(entradasVisibles(SECCIONES_BECA, roles)).map((p) => p.id);
const navegacion = (roles: string[]) => filtrarNavegacionPorRoles(roles).map((x) => x.id);

describe("renovación en «Mi beca» y en la navegación (RF-26)", () => {
  it("la pestaña «Renovación» la ven el becario y el coordinador, en el orden de Figma 09", () => {
    expect(pestanas(["BECARIO"])).toEqual(expect.arrayContaining(["mi-beca", "renovacion"]));
    expect(pestanas(["COORDINADOR"])).toContain("renovacion");
    expect(pestanas(["BECARIO"]).indexOf("renovacion")).toBeGreaterThan(pestanas(["BECARIO"]).indexOf("mi-beca"));
  });

  it("HU-26.2 Escenario 9: Dirección y Finanzas no ven la sección «Renovación»", () => {
    expect(pestanas(["DIRECCION"])).not.toContain("renovacion");
    expect(pestanas(["FINANZAS"])).not.toContain("renovacion");
  });

  it("solo el coordinador ve «Renovaciones» en la navegación", () => {
    expect(navegacion(["COORDINADOR"])).toContain("renovaciones");
    for (const rol of ["BECARIO", "DIRECCION", "FINANZAS"]) {
      expect(navegacion([rol])).not.toContain("renovaciones");
    }
  });

  it("«Renovaciones» va después de «Becas» y antes de «Pausas» en el orden global de la barra", () => {
    const ids = navegacion(["COORDINADOR"]);
    expect(ids.indexOf("renovaciones")).toBeGreaterThan(ids.indexOf("becas"));
    if (ids.includes("pausas")) {
      expect(ids.indexOf("renovaciones")).toBeLessThan(ids.indexOf("pausas"));
    }
  });

  it("la sección «Renovación» va en la columna principal de «Mi beca»", () => {
    expect(SECCIONES_BECA.find((e) => e.id === "renovacion")?.columna ?? "principal").toBe("principal");
  });
});
