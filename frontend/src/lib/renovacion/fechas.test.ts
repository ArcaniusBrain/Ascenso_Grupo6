import { execFileSync } from "node:child_process";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { formatearCierre, formatearDia, formatearInstante } from "@/lib/renovacion/fechas";

const RAIZ = path.resolve(__dirname, "../../..");

/** Ejecuta los formateadores en otro proceso con la zona horaria del dispositivo indicada. */
function formatearEn(zona: string): string {
  const codigo = [
    'import { formatearDia, formatearCierre, formatearInstante } from "./src/lib/renovacion/fechas.ts";',
    'process.stdout.write(JSON.stringify([formatearDia("2026-12-01"), formatearCierre("2026-12-15"), formatearInstante("2026-12-16T03:59:00Z")]));',
  ].join(" ");
  return execFileSync(process.execPath, ["--experimental-strip-types", "--no-warnings", "--input-type=module", "-e", codigo], {
    cwd: RAIZ,
    env: { ...process.env, TZ: zona },
    encoding: "utf-8",
  });
}

describe("fechas de la ventana de renovación (design §4)", () => {
  it("muestra el día como en Figma 09 y el cierre hasta las 23:59 (R20)", () => {
    expect(formatearDia("2026-12-15")).toBe("15 dic 2026");
    expect(formatearCierre("2026-12-15")).toBe("15 dic 2026, 23:59");
    expect(formatearDia("sin fecha")).toBe("sin fecha");
  });

  it("muestra los instantes en UTC-4", () => {
    // 16 dic 2026 a las 03:59 UTC son las 23:59 del 15 dic en Caracas (HU-26.1 Escenario 7).
    expect(formatearInstante("2026-12-16T03:59:00Z")).toBe("15 dic 2026, 23:59");
    expect(formatearInstante("no")).toBe("no");
  });

  it("Dispositivo en otra zona horaria: el mismo resultado en UTC, UTC-4 y UTC+9", () => {
    const esperado = JSON.stringify(["01 dic 2026", "15 dic 2026, 23:59", "15 dic 2026, 23:59"]);
    for (const zona of ["UTC", "America/Caracas", "Asia/Tokyo"]) {
      expect(formatearEn(zona)).toBe(esperado);
    }
  });
});
