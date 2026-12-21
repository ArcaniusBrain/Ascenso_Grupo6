import { describe, expect, it } from "vitest";
import { CONSECUENCIA_PENDIENTE, SIN_EVALUACIONES, modeloPermanenciaBecario } from "@/lib/permanencia/becario";
import type { EvaluacionPermanenciaBecarioDto } from "@/lib/contratos/s5-permanencia";

function evaluacion(cambios: Partial<EvaluacionPermanenciaBecarioDto>): EvaluacionPermanenciaBecarioDto {
  return {
    evaluacionId: "e1",
    codigoPeriodo: "2026-2",
    resultado: "NO_CUMPLE",
    condicionesIncumplidas: ["Promedio mínimo 14"],
    consecuencia: null,
    siguientePaso: null,
    mensaje: null,
    evaluadoUtc: "2027-03-01T13:00:00Z",
    resultados: [
      { condicion: "Promedio mínimo 14", cumple: false },
      { condicion: "Reporte académico", cumple: true },
    ],
    ...cambios,
  };
}

describe("«Condiciones de permanencia» en «Mi beca» (HU-25.2)", () => {
  it("E4: Lucía ve la condición incumplida, el periodo, la suspensión y el siguiente paso", () => {
    const modelo = modeloPermanenciaBecario({
      ok: true,
      datos: [evaluacion({ consecuencia: "SUSPENSION", siguientePaso: "Presentar plan de recuperación académica" })],
    });
    if (modelo.tipo !== "evaluaciones") throw new Error("se esperaban evaluaciones");
    expect(modelo.ultima.periodo).toBe("2026-2");
    expect(modelo.ultima.filas).toEqual([
      { condicion: "Promedio mínimo 14", texto: "No cumple", tono: "alerta" },
      { condicion: "Reporte académico", texto: "Cumple", tono: "exito" },
    ]);
    expect(modelo.ultima.incumplimiento).toEqual({
      condiciones: "Promedio mínimo 14",
      consecuencia: "Suspensión",
      siguientePaso: "Presentar plan de recuperación académica",
    });
    expect(modelo.ultima.avisoRevocacion).toBeNull();
    expect(JSON.stringify(modelo)).not.toMatch(/justificaci/i);
  });

  it("E5: Pedro cumple: cada condición marcada como cumplida, el mensaje y ningún incumplimiento", () => {
    const modelo = modeloPermanenciaBecario({
      ok: true,
      datos: [
        evaluacion({
          resultado: "CUMPLE",
          condicionesIncumplidas: [],
          resultados: [{ condicion: "Promedio mínimo 14", cumple: true }],
          mensaje: "Cumples las condiciones de permanencia del periodo 2026-2.",
        }),
      ],
    });
    if (modelo.tipo !== "evaluaciones") throw new Error("se esperaban evaluaciones");
    expect(modelo.ultima.resultado).toBe("Cumple");
    expect(modelo.ultima.filas.every((f) => f.texto === "Cumple")).toBe(true);
    expect(modelo.ultima.mensajeCumple).toBe("Cumples las condiciones de permanencia del periodo 2026-2.");
    expect(modelo.ultima.incumplimiento).toBeNull();
  });

  it("E6: con 404 (beca ajena) la sección no muestra datos", () => {
    expect(modeloPermanenciaBecario({ ok: false, status: 404, mensaje: "La beca no existe." })).toEqual({ tipo: "oculta" });
  });

  it("E9: beca revocada: el aviso de que no puede reactivarse y debe postular de nuevo", () => {
    const modelo = modeloPermanenciaBecario({
      ok: true,
      datos: [
        evaluacion({
          consecuencia: "REVOCACION",
          siguientePaso: "Postular de nuevo en el próximo ciclo",
          mensaje: "Tu beca no puede reactivarse. Para continuar, debes postular de nuevo.",
        }),
      ],
    });
    expect(modelo.tipo === "evaluaciones" && modelo.ultima.avisoRevocacion).toBe(
      "Tu beca no puede reactivarse. Para continuar, debes postular de nuevo."
    );
  });

  it("«No cumple» sin consecuencia todavía: «Pendiente de definir por el coordinador» (pregunta abierta 4)", () => {
    const modelo = modeloPermanenciaBecario({ ok: true, datos: [evaluacion({})] });
    expect(modelo.tipo === "evaluaciones" && modelo.ultima.incumplimiento?.consecuencia).toBe(CONSECUENCIA_PENDIENTE);
  });

  it("la última evaluación va arriba y las anteriores debajo; sin evaluaciones, el texto técnico", () => {
    const modelo = modeloPermanenciaBecario({
      ok: true,
      datos: [
        evaluacion({ evaluacionId: "vieja", codigoPeriodo: "2026-1", resultado: "CUMPLE", evaluadoUtc: "2026-09-01T13:00:00Z" }),
        evaluacion({ evaluacionId: "nueva", evaluadoUtc: "2027-03-01T13:00:00Z" }),
      ],
    });
    if (modelo.tipo !== "evaluaciones") throw new Error("se esperaban evaluaciones");
    expect(modelo.ultima.periodo).toBe("2026-2");
    expect(modelo.anteriores).toEqual([{ clave: "vieja", periodo: "2026-1", resultado: "Cumple", tono: "exito" }]);
    expect(modeloPermanenciaBecario({ ok: true, datos: [] })).toEqual({ tipo: "vacia", texto: SIN_EVALUACIONES });
  });
});

describe("sección «Condiciones de permanencia» en `SECCIONES_BECA` (design §8)", () => {
  it("solo el becario la recibe, en la pestaña «Mi beca» después de los datos de la beca", async () => {
    const { SECCIONES_BECA } = await import("@/lib/becas/secciones");
    const { entradasVisibles } = await import("@/lib/becas/pestanas");
    const ids = (roles: string[]) => entradasVisibles(SECCIONES_BECA, roles).map((e) => e.id);

    expect(ids(["BECARIO"])).toContain("permanencia");
    for (const rol of ["POSTULANTE", "COORDINADOR", "DIRECCION", "FINANZAS"]) {
      expect(ids([rol])).not.toContain("permanencia");
    }
    const entrada = SECCIONES_BECA.find((e) => e.id === "permanencia");
    expect(entrada?.pestana).toBe("mi-beca");
    // Figma 09: «Condiciones de permanencia» va en la columna ancha; «Datos de la beca» (resumen) en la lateral.
    expect(entrada?.columna).toBe("principal");
    expect(ids(["BECARIO"]).indexOf("permanencia")).toBeGreaterThan(ids(["BECARIO"]).indexOf("resumen"));
  });
});
