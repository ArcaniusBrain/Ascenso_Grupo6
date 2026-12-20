import { describe, expect, it } from "vitest";
import { entradasVisibles } from "@/lib/becas/pestanas";
import { SECCIONES_BECA } from "@/lib/becas/secciones";
import { filtrarNavegacionPorRoles } from "@/lib/navegacion";

const PROPIAS = ["gestion-estado", "suspension-becario"];

function propiasVisibles(roles: string[]): string[] {
  return entradasVisibles(SECCIONES_BECA, roles)
    .map((e) => e.id)
    .filter((id) => PROPIAS.includes(id));
}

describe("secciones de «Mi beca» de mostrar-gestion-estado-beca (design D2)", () => {
  it("el coordinador ve «Estado de la beca» y el becario «Tu suspensión», ambas en «Mi beca»", () => {
    expect(propiasVisibles(["COORDINADOR"])).toEqual(["gestion-estado"]);
    expect(propiasVisibles(["BECARIO"])).toEqual(["suspension-becario"]);
    expect(SECCIONES_BECA.filter((e) => PROPIAS.includes(e.id)).every((e) => e.pestana === "mi-beca")).toBe(true);
  });

  it("Dirección y Finanzas no ven ninguna de las dos", () => {
    expect(propiasVisibles(["DIRECCION"])).toEqual([]);
    expect(propiasVisibles(["FINANZAS"])).toEqual([]);
  });

  it("la suspensión del becario va antes de los datos de la beca y la gestión después", () => {
    const becario = entradasVisibles(SECCIONES_BECA, ["BECARIO"]).map((e) => e.id);
    expect(becario.indexOf("suspension-becario")).toBeLessThan(becario.indexOf("resumen"));
    const coordinador = entradasVisibles(SECCIONES_BECA, ["COORDINADOR"]).map((e) => e.id);
    expect(coordinador.indexOf("gestion-estado")).toBeGreaterThan(coordinador.indexOf("resumen"));
  });
});

describe("navegación de la bandeja de suspensiones (design D8)", () => {
  it("solo el coordinador ve «Suspensiones»", () => {
    expect(filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id)).toContain("suspensiones");
    for (const rol of ["BECARIO", "POSTULANTE", "DIRECCION", "FINANZAS"]) {
      expect(filtrarNavegacionPorRoles([rol]).map((x) => x.id)).not.toContain("suspensiones");
    }
    const item = filtrarNavegacionPorRoles(["COORDINADOR"]).find((x) => x.id === "suspensiones");
    expect(item).toMatchObject({ etiqueta: "Suspensiones", href: "/suspensiones", rf: "RF-21" });
  });
});
