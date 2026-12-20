import { describe, expect, it } from "vitest";
import { formatearFechaHoraNegocio } from "@/lib/fondos-auditoria/formato";

describe("formatearFechaHoraNegocio (UTC-4, R20)", () => {
  it("muestra la hora de Caracas aunque el día UTC ya haya cambiado", () => {
    expect(formatearFechaHoraNegocio("2026-12-15T03:59:00Z")).toBe("14 dic 2026, 23:59");
  });

  it("devuelve tal cual un texto que no es fecha", () => {
    expect(formatearFechaHoraNegocio("sin fecha")).toBe("sin fecha");
  });
});
