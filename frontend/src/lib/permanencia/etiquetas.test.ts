import { describe, expect, it } from "vitest";
import {
  etiquetaConsecuencia,
  etiquetaResultado,
  etiquetaVia,
  ordenarPorGravedad,
  tonoResultado,
} from "@/lib/permanencia/etiquetas";
import { etiquetaEstadoBeca } from "@/lib/becas/presentacion";

describe("etiquetas de permanencia (RF-25)", () => {
  it("R41: las consecuencias se ordenan por gravedad, sin repetir y sin códigos desconocidos", () => {
    expect(ordenarPorGravedad(["REVOCACION", "LLAMADO_ATENCION", "OTRA", "revocacion"])).toEqual([
      { codigo: "LLAMADO_ATENCION", etiqueta: "Llamado de atención" },
      { codigo: "REVOCACION", etiqueta: "Revocación" },
    ]);
    expect(etiquetaConsecuencia("SUSPENSION")).toBe("Suspensión");
    expect(etiquetaConsecuencia(null)).toBe("");
  });

  it("HU-25.1: las tres vías de entrega del reporte", () => {
    expect(etiquetaVia("BECARIO")).toBe("Becario");
    expect(etiquetaVia("ENLACE_UNIVERSIDAD")).toBe("Enlace de universidad");
    expect(etiquetaVia("API_UNIVERSIDAD")).toBe("API de la universidad");
  });

  it("resultado y estado de la beca como los escribe la HU; ámbar solo para «No cumple»", () => {
    expect(etiquetaResultado("CUMPLE")).toBe("Cumple");
    expect(etiquetaResultado("NO_CUMPLE")).toBe("No cumple");
    expect(tonoResultado(true)).toBe("exito");
    expect(tonoResultado(false)).toBe("alerta");
    expect(etiquetaEstadoBeca("SUSPENDIDA")).toBe("Suspendida");
  });
});
