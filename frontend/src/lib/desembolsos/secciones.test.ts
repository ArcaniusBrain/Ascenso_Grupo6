import { describe, expect, it } from "vitest";
import { entradasVisibles, pestanasVisibles } from "@/lib/becas/pestanas";
import { filtrarNavegacionPorRoles } from "@/lib/navegacion";
import { ROLES_SECCION_DATOS_PAGO, ROLES_SECCION_DESEMBOLSOS, esFinanzas } from "@/lib/desembolsos/roles";

const entradas = [
  { id: "resumen", pestana: "mi-beca" as const, orden: 10, roles: ["BECARIO", "COORDINADOR", "DIRECCION", "FINANZAS"] },
  { id: "desembolsos", pestana: "desembolsos" as const, orden: 10, roles: ROLES_SECCION_DESEMBOLSOS },
  { id: "datos-pago", pestana: "datos-pago" as const, orden: 10, roles: ROLES_SECCION_DATOS_PAGO },
];

const ids = (roles: string[]) => entradasVisibles(entradas, roles).map((e) => e.id);

describe("secciones de desembolsos y datos de pago por rol", () => {
  it("el titular y Finanzas ven las dos; el coordinador solo los desembolsos", () => {
    expect(ids(["BECARIO"])).toEqual(["resumen", "desembolsos", "datos-pago"]);
    expect(ids(["POSTULANTE"])).toEqual(["desembolsos", "datos-pago"]);
    expect(ids(["FINANZAS"])).toEqual(["resumen", "desembolsos", "datos-pago"]);
    expect(ids(["COORDINADOR"])).toEqual(["resumen", "desembolsos"]);
  });

  it("Dirección, comité y enlace no ven ninguna de las dos", () => {
    expect(ids(["DIRECCION"])).toEqual(["resumen"]);
    expect(ids(["COMITE"])).toEqual([]);
    expect(pestanasVisibles(entradasVisibles(entradas, ["ENLACE_UNIVERSIDAD"]))).toEqual([]);
    expect(esFinanzas(["finanzas"])).toBe(true);
    expect(esFinanzas(["COORDINADOR"])).toBe(false);
  });
});

describe("navegación de la bandeja de desembolsos (HU-20.1 FA-7)", () => {
  it("Finanzas tiene «Desembolsos»; una coordinadora y el becario no", () => {
    const finanzas = filtrarNavegacionPorRoles(["FINANZAS"]);
    expect(finanzas.find((i) => i.id === "desembolsos")?.href).toBe("/desembolsos");
    expect(filtrarNavegacionPorRoles(["COORDINADOR"]).map((i) => i.id)).not.toContain("desembolsos");
    expect(filtrarNavegacionPorRoles(["BECARIO"]).map((i) => i.id)).not.toContain("desembolsos");
    expect(filtrarNavegacionPorRoles(["DIRECCION"]).map((i) => i.id)).not.toContain("desembolsos");
  });

  it("sigue el orden global de la base: después de «Inicio» y antes de la configuración del catálogo", () => {
    const ids = filtrarNavegacionPorRoles(["FINANZAS"]).map((i) => i.id);
    expect(ids.slice(0, 2)).toEqual(["inicio", "desembolsos"]);
    expect(ids.indexOf("desembolsos")).toBeLessThan(ids.indexOf("programas"));
  });
});
