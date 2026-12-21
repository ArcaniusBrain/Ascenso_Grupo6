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
  it("el coordinador ve «Estado de la beca» y el becario el aviso de suspensión, ambas en «Mi beca»", () => {
    expect(propiasVisibles(["COORDINADOR"])).toEqual(["gestion-estado"]);
    expect(propiasVisibles(["BECARIO"])).toEqual(["suspension-becario"]);
    expect(SECCIONES_BECA.filter((e) => PROPIAS.includes(e.id)).every((e) => e.pestana === "mi-beca")).toBe(true);
  });

  it("Dirección y Finanzas no ven ninguna de las dos", () => {
    expect(propiasVisibles(["DIRECCION"])).toEqual([]);
    expect(propiasVisibles(["FINANZAS"])).toEqual([]);
  });

  it("Figma 21: la suspensión del becario va en el hueco `aviso` (bajo la franja) y no pinta contenido", async () => {
    const entrada = SECCIONES_BECA.find((e) => e.id === "suspension-becario");
    expect(entrada?.aviso).toBeTypeOf("function");
    expect(entrada?.componente({} as never)).toBeNull();
  });

  it("Figma 21: sin suspensión el aviso es `null` de verdad, para no tapar el aviso de otro bloque", async () => {
    const entrada = SECCIONES_BECA.find((e) => e.id === "suspension-becario");
    const ctx = { beca: { estado: "Activa", becaId: "b1" } } as never;
    expect(await entrada?.aviso?.(ctx)).toBeNull();
  });

  it("Figma 19: «Estado de la beca» va en la columna principal y «Datos de la beca» en la lateral", () => {
    const gestion = SECCIONES_BECA.find((e) => e.id === "gestion-estado");
    const resumen = SECCIONES_BECA.find((e) => e.id === "resumen");
    expect(gestion?.columna ?? "principal").toBe("principal");
    expect(resumen?.columna).toBe("lateral");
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
