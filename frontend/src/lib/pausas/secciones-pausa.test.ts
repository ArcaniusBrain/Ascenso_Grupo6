import { describe, expect, it } from "vitest";
import { entradasVisibles } from "@/lib/becas/pestanas";
import { SECCIONES_BECA } from "@/lib/becas/secciones";

describe("entrada «pausa» de «Mi beca» (mostrar-pausa, design D2)", () => {
  const ids = (roles: string[]) => entradasVisibles(SECCIONES_BECA, roles).map((e) => e.id);

  it("se declara para el becario y el coordinador, en la pestaña «Mi beca», con su acción de franja", () => {
    const entrada = SECCIONES_BECA.find((e) => e.id === "pausa");
    expect(entrada?.pestana).toBe("mi-beca");
    expect(entrada?.accionFranja).toBeTypeOf("function");
    // Va en la columna principal (la ancha) de «Mi beca», no en la lateral del resumen.
    expect(entrada?.columna ?? "principal").toBe("principal");
    expect(ids(["BECARIO"])).toContain("pausa");
    expect(ids(["COORDINADOR"])).toContain("pausa");
  });

  it("no se declara para Dirección ni Finanzas (S4 les respondería 403)", () => {
    expect(ids(["DIRECCION"])).not.toContain("pausa");
    expect(ids(["FINANZAS"])).not.toContain("pausa");
  });
});
