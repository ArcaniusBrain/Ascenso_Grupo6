import { describe, expect, it } from "vitest";
import {
  SIN_CONSECUENCIAS_PENDIENTES,
  consultaPrograma,
  modeloBandeja,
  opcionesPrograma,
  programaFiltrado,
} from "@/lib/permanencia/bandeja";
import type { CasoPendienteConsecuenciaDto } from "@/lib/contratos/s4-permanencia";
import type { PendientesEvaluacionDto } from "@/lib/contratos/s5-permanencia";

const catalogo = [
  { id: "ing", nombre: "Becas Ingeniería" },
  { id: "sal", nombre: "Becas Salud" },
];

const vacioS5: PendientesEvaluacionDto = { items: [], mensaje: "No hay reportes académicos pendientes de evaluar." };

describe("bandeja «Permanencia» del coordinador (HU-25.1 y HU-25.2)", () => {
  it("el filtro ofrece solo los programas asignados y no acepta uno ajeno", () => {
    expect(opcionesPrograma(["ing"], catalogo)).toEqual([{ valor: "ing", etiqueta: "Becas Ingeniería" }]);
    expect(programaFiltrado("ing", ["ing"])).toBe("ing");
    expect(programaFiltrado("sal", ["ing"])).toBeNull();
    expect(consultaPrograma("ing")).toBe("?programaId=ing");
    expect(consultaPrograma(null)).toBe("");
  });

  it("HU-25.1 E6: sin reportes pendientes muestra el literal de S5", () => {
    const modelo = modeloBandeja({ ok: true, datos: vacioS5 }, { ok: true, datos: [] }, catalogo);
    expect(modelo.tipo === "bandeja" && modelo.vacioReportes).toBe("No hay reportes académicos pendientes de evaluar.");
    expect(modelo.tipo === "bandeja" && modelo.vacioConsecuencias).toBe(SIN_CONSECUENCIAS_PENDIENTES);
  });

  it("HU-25.1 E11: el reporte que llegó por API aparece en la lista y se puede abrir", () => {
    const modelo = modeloBandeja(
      {
        ok: true,
        datos: {
          items: [
            {
              reporteId: "r1",
              becaId: "b1",
              programaId: "ing",
              codigoPeriodo: "2026-2",
              nombreBecario: "Lucía Pérez",
              origen: "API_UNIVERSIDAD",
              tardio: true,
              entregadoUtc: "2027-02-15T14:00:00Z",
            },
          ],
        },
      },
      { ok: true, datos: [] },
      catalogo
    );
    if (modelo.tipo !== "bandeja") throw new Error("se esperaba la bandeja");
    expect(modelo.reportes).toEqual([
      {
        reporteId: "r1",
        becario: "Lucía Pérez",
        programa: "Becas Ingeniería",
        periodo: "2026-2",
        via: "API de la universidad",
        entregado: expect.stringContaining("2027"),
        tardio: true,
        href: "/permanencia/reportes/r1",
      },
    ]);
  });

  it("HU-25.2 pasos 1 y 2: el caso «No cumple» se lista con su periodo y condición y se puede abrir", () => {
    const caso: CasoPendienteConsecuenciaDto = {
      evaluacionCumplimientoId: "e1",
      becaId: "b1",
      programaId: "ing",
      postulanteId: "x",
      nombreBecario: "Lucía Pérez",
      estadoBeca: "Activa",
      codigoPeriodo: "2026-2",
      condicionesIncumplidas: ["Promedio mínimo 14"],
      detectadoUtc: "2027-03-01T13:00:00Z",
    };
    const modelo = modeloBandeja({ ok: true, datos: vacioS5 }, { ok: true, datos: [caso] }, catalogo);
    if (modelo.tipo !== "bandeja") throw new Error("se esperaba la bandeja");
    expect(modelo.consecuencias).toEqual([
      {
        clave: "e1",
        becario: "Lucía Pérez",
        programa: "Becas Ingeniería",
        periodo: "2026-2",
        condicion: "Promedio mínimo 14",
        estadoBeca: "Activa",
        href: "/permanencia/consecuencias/b1?evaluacion=e1",
      },
    ]);
  });

  it("HU-25.1 E10: con un 403 (programa ajeno o sin programas) no se muestra ninguna fila", () => {
    const modelo = modeloBandeja(
      { ok: false, status: 403, mensaje: "No coordinas este programa." },
      { ok: true, datos: [] },
      catalogo
    );
    expect(modelo).toEqual({ tipo: "accesoDenegado", mensaje: "No coordinas este programa." });
  });

  it("un error de un servicio se muestra en su superficie sin ocultar la otra", () => {
    const modelo = modeloBandeja({ ok: false, status: 503, mensaje: "S5 no responde" }, { ok: true, datos: [] }, catalogo);
    expect(modelo.tipo === "bandeja" && modelo.errorReportes).toBe("S5 no responde");
    expect(modelo.tipo === "bandeja" && modelo.errorConsecuencias).toBeNull();
  });
});
