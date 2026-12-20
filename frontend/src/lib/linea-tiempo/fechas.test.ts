import { execFileSync } from "node:child_process";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { fechaConHora, fechaCorta } from "@/lib/linea-tiempo/fechas";

const RAIZ = path.resolve(__dirname, "../../..");

/** Ejecuta los formateadores en otro proceso con la zona horaria indicada, como el servidor o el navegador. */
function formatearEn(zona: string, iso: string): string {
  const codigo = `import { fechaCorta, fechaConHora } from "./src/lib/linea-tiempo/fechas.ts"; process.stdout.write(fechaCorta(${JSON.stringify(iso)}) + "|" + fechaConHora(${JSON.stringify(iso)}));`;
  return execFileSync(process.execPath, ["--experimental-strip-types", "--no-warnings", "--input-type=module", "-e", codigo], {
    cwd: RAIZ,
    env: { ...process.env, TZ: zona },
    encoding: "utf-8",
  });
}

describe("fechas de la línea de tiempo (R20, UTC-4)", () => {
  it("la fila muestra la fecha corta de Figma, sin punto en el mes", () => {
    expect(fechaCorta("2026-11-15T10:32:00-04:00")).toBe("15 nov 2026");
    expect(fechaCorta("2026-08-03T09:00:00-04:00")).toBe("03 ago 2026");
  });

  it("la vista completa y el detalle muestran la fecha con hora", () => {
    expect(fechaConHora("2026-11-15T10:32:00-04:00")).toBe("15 nov 2026, 10:32");
  });

  it("un evento a las 23:30 de UTC-4 no cambia de día aunque el proceso corra en UTC", () => {
    const iso = "2026-11-15T23:30:00-04:00";
    expect(fechaCorta(iso)).toBe("15 nov 2026");
    for (const zona of ["UTC", "Asia/Tokyo", "Pacific/Honolulu"]) {
      expect(formatearEn(zona, iso)).toBe("15 nov 2026|15 nov 2026, 23:30");
    }
  });

  it("una fecha sin hora se muestra tal cual y un texto que no es fecha no cambia", () => {
    expect(fechaCorta("2026-12-15")).toBe("15 dic 2026");
    expect(fechaConHora("2026-12-15")).toBe("15 dic 2026");
    expect(fechaCorta("sin fecha")).toBe("sin fecha");
  });
});
