import { describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import { POLITICA_SIN_DEFINIR, cuerpoPolitica, modeloPolitica } from "@/lib/permanencia/politica";
import type { PoliticaConsecuenciasDto } from "@/lib/contratos/s2-permanencia";

const base: PoliticaConsecuenciasDto = {
  programaId: "p1",
  tieneCondicionesPermanencia: true,
  mensajeSinCondiciones: null,
  rutaConfiguracionPrograma: "/api/v1/programas/p1/condiciones",
  contempladas: [],
  descripcion: null,
};

describe("política de consecuencias en la vista de programa (HU-25.1)", () => {
  it("E1: registra dos consecuencias y la descripción, y la sección las muestra en orden de gravedad", () => {
    expect(cuerpoPolitica(["SUSPENSION", "LLAMADO_ATENCION"], "  Primero un llamado y luego suspensión.  ")).toEqual({
      contempladas: ["LLAMADO_ATENCION", "SUSPENSION"],
      descripcion: "Primero un llamado y luego suspensión.",
    });

    const modelo = modeloPolitica({
      ok: true,
      datos: { ...base, contempladas: ["SUSPENSION", "LLAMADO_ATENCION"], descripcion: "Primero un llamado." },
    });
    expect(modelo).toEqual({
      tipo: "politica",
      contempladas: [
        { codigo: "LLAMADO_ATENCION", etiqueta: "Llamado de atención" },
        { codigo: "SUSPENSION", etiqueta: "Suspensión" },
      ],
      descripcion: "Primero un llamado.",
      vacio: null,
    });
  });

  it("sin política todavía muestra el texto técnico", () => {
    const modelo = modeloPolitica({ ok: true, datos: base });
    expect(modelo.tipo === "politica" && modelo.vacio).toBe(POLITICA_SIN_DEFINIR);
  });

  it("E2: sin consecuencias marcadas se envía tal cual y se muestra el mensaje del sistema", () => {
    expect(cuerpoPolitica([], "")).toEqual({ contempladas: [], descripcion: null });
    const error = new ErrorApiAscenso({
      status: 422,
      code: "POLITICA_SIN_CONSECUENCIAS",
      detail: "Marca al menos una consecuencia de la política del programa.",
    });
    expect(mensajeDeError(error)).toBe("Marca al menos una consecuencia de la política del programa.");
  });

  it("E7: a una coordinadora de otro programa (403) o sin programa (404) no se le pinta la sección", () => {
    expect(modeloPolitica({ ok: false, status: 403, mensaje: "Acceso denegado" })).toEqual({ tipo: "oculta" });
    expect(modeloPolitica({ ok: false, status: 404, mensaje: "No existe" })).toEqual({ tipo: "oculta" });
    expect(modeloPolitica({ ok: false, status: 503, mensaje: "S2 no responde" })).toEqual({ tipo: "error", mensaje: "S2 no responde" });
  });

  it("E9: programa sin condiciones de permanencia: mensaje literal y enlace a las condiciones", () => {
    const modelo = modeloPolitica({
      ok: true,
      datos: {
        ...base,
        tieneCondicionesPermanencia: false,
        mensajeSinCondiciones: "Este programa no tiene condiciones de permanencia definidas.",
      },
    });
    expect(modelo).toEqual({
      tipo: "sinCondiciones",
      mensaje: "Este programa no tiene condiciones de permanencia definidas.",
      enlace: "#condiciones-permanencia",
    });
  });
});
