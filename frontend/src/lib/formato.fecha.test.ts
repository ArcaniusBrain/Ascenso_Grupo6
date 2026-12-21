import { execFileSync } from "node:child_process";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { formatearFechaCorta, formatearFechaHora } from "@/lib/formato";

const RAIZ = path.resolve(__dirname, "../..");

/** Ejecuta el formateador en otro proceso con la zona horaria indicada, como en el navegador de la persona. */
function formatearEn(zona: string, iso: string): string {
  return execFileSync(
    process.execPath,
    ["--experimental-strip-types", "--no-warnings", "--input-type=module", "-e", `import { formatearFechaCorta } from "./src/lib/formato.ts"; process.stdout.write(formatearFechaCorta(${JSON.stringify(iso)}));`],
    { cwd: RAIZ, env: { ...process.env, TZ: zona }, encoding: "utf-8" }
  );
}

describe("formatearFechaCorta", () => {
  it("una fecha sin hora conserva su día en cualquier zona horaria del dispositivo", () => {
    const esperada = formatearFechaCorta("2026-12-15");
    expect(esperada).toContain("15");
    for (const zona of ["UTC", "America/Caracas", "Asia/Tokyo", "Pacific/Honolulu"]) {
      expect(formatearEn(zona, "2026-12-15")).toBe(esperada);
    }
  });

  it("una fecha con hora se muestra en UTC-4 (R20)", () => {
    // 15 dic 2026 a las 02:00 UTC son las 22:00 del 14 dic en Caracas.
    expect(formatearFechaCorta("2026-12-15T02:00:00Z")).toBe(formatearFechaCorta("2026-12-14"));
  });

  it("devuelve el texto original si no es una fecha", () => {
    expect(formatearFechaCorta("sin fecha")).toBe("sin fecha");
  });
});

describe("formato de fecha de Figma", () => {
  it("usa el mes abreviado sin punto y el día con dos cifras", () => {
    expect(formatearFechaCorta("2026-12-15")).toBe("15 dic 2026");
    expect(formatearFechaCorta("2026-09-02")).toBe("02 sep 2026");
    expect(formatearFechaCorta("2026-08-03T15:00:00Z")).toBe("03 ago 2026");
  });

  it("la fecha con hora va en UTC-4 y con reloj de 24 horas", () => {
    expect(formatearFechaHora("2026-12-15T13:40:00Z")).toBe("15 dic 2026, 09:40");
    expect(formatearFechaHora("2026-12-15T03:59:00Z")).toBe("14 dic 2026, 23:59");
    expect(formatearFechaHora("2026-12-15")).toBe("15 dic 2026");
  });

  it("una fecha imposible se devuelve tal cual", () => {
    expect(formatearFechaCorta("2026-13-40")).toBe("2026-13-40");
  });
});
