import { describe, expect, it } from "vitest";
import { entradasVisibles, pestanasVisibles } from "@/lib/becas/pestanas";
import { SECCIONES_BECA } from "@/lib/becas/secciones";

describe("pestaña «Reporte académico» de «Mi beca» (design D2 y D3)", () => {
  const conReporte = (roles: string[]) =>
    pestanasVisibles(entradasVisibles(SECCIONES_BECA, roles)).some((p) => p.id === "reporte-academico");

  it("la ven el becario y el coordinador", () => {
    expect(conReporte(["BECARIO"])).toBe(true);
    expect(conReporte(["COORDINADOR"])).toBe(true);
  });

  it("Dirección y Finanzas no la ven: S5 no les da lectura de los reportes", () => {
    expect(conReporte(["DIRECCION"])).toBe(false);
    expect(conReporte(["FINANZAS"])).toBe(false);
  });
});
