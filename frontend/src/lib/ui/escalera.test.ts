import { describe, expect, it } from "vitest";
import { ALTURA_INICIAL_REM, PASO_REM, calcularPeldanos } from "@/lib/ui/escalera";

describe("escalera de desembolsos", () => {
  it("ordena por fecha y cada peldaño sube un paso", () => {
    const peldanos = calcularPeldanos([
      { id: "c", fecha: "2026-11-15", etiqueta: "15 nov 2026", detalle: "$ 500, pagado", estado: "pagado" },
      { id: "a", fecha: "2026-09-15", etiqueta: "15 sep 2026", detalle: "$ 500, pagado", estado: "pagado" },
      { id: "d", fecha: "2026-12-15", etiqueta: "15 dic 2026", detalle: "$ 500, programado", estado: "programado" },
    ]);

    expect(peldanos.map((p) => p.id)).toEqual(["a", "c", "d"]);
    expect(peldanos.map((p) => p.alturaRem)).toEqual([
      ALTURA_INICIAL_REM,
      ALTURA_INICIAL_REM + PASO_REM,
      ALTURA_INICIAL_REM + 2 * PASO_REM,
    ]);
  });

  it("sin desembolsos no hay peldaños", () => {
    expect(calcularPeldanos([])).toEqual([]);
  });
});
