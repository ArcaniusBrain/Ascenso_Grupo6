import { describe, expect, it } from "vitest";
import {
  PENDIENTE_APLICAR_CONSECUENCIA,
  cuerpoEvaluacion,
  marcasIniciales,
  reaccionErrorEvaluacion,
  resumenEvaluacion,
  SIN_CONDICIONES,
  vistaEvaluacion,
} from "@/lib/permanencia/evaluacion";
import type { EvaluacionCumplimientoDto } from "@/lib/contratos/s5-permanencia";

function evaluacion(cumple: boolean): EvaluacionCumplimientoDto {
  return {
    evaluacionId: "e1",
    reporteId: "r1",
    becaId: "b1",
    codigoPeriodo: "2026-2",
    resultado: cumple ? "CUMPLE" : "NO_CUMPLE",
    resultados: [{ condicion: "Promedio mínimo 14", cumple }],
    condicionesIncumplidas: cumple ? [] : ["Promedio mínimo 14"],
    evaluadorId: "c1",
    evaluadoUtc: "2027-03-01T13:00:00Z",
  };
}

describe("evaluar un reporte (HU-25.1)", () => {
  it("las condiciones empiezan sin marca", () => {
    expect(marcasIniciales(["Promedio mínimo 14", "Reporte académico"])).toEqual({
      "Promedio mínimo 14": null,
      "Reporte académico": null,
    });
  });

  it("E3: becario que cumple: «Cumple» y ninguna consecuencia pendiente", () => {
    const resumen = resumenEvaluacion(evaluacion(true));
    expect(resumen.resultado).toBe("Cumple");
    expect(resumen.tono).toBe("exito");
    expect(resumen.avisoPendiente).toBeNull();
  });

  it("E4: becario que no cumple: «No cumple» y queda pendiente aplicar la consecuencia", () => {
    const resumen = resumenEvaluacion(evaluacion(false));
    expect(resumen.resultado).toBe("No cumple");
    expect(resumen.filas).toEqual([{ condicion: "Promedio mínimo 14", texto: "No cumple", tono: "alerta" }]);
    expect(resumen.avisoPendiente).toBe(PENDIENTE_APLICAR_CONSECUENCIA);
  });

  it("E5: con una condición sin marcar se envía `cumple: null` para que S5 responda el literal", () => {
    const condiciones = ["Promedio mínimo 14", "Reporte académico"];
    const marcas = { ...marcasIniciales(condiciones), "Promedio mínimo 14": true };
    expect(cuerpoEvaluacion(condiciones, marcas)).toEqual({
      resultados: [
        { condicion: "Promedio mínimo 14", cumple: true },
        { condicion: "Reporte académico", cumple: null },
      ],
    });
    expect(
      reaccionErrorEvaluacion({ status: 422, code: "CONDICION_SIN_MARCAR", message: "Indica si se cumple cada condición de permanencia." })
    ).toEqual({ mensaje: "Indica si se cumple cada condición de permanencia.", recargar: false });
  });

  it("E8: si otra sesión ya evaluó el reporte (409), se muestra el mensaje y se recarga la evaluación válida", () => {
    expect(reaccionErrorEvaluacion({ status: 409, code: "EVALUACION_YA_REGISTRADA", message: "El reporte ya fue evaluado." })).toEqual({
      mensaje: "El reporte ya fue evaluado.",
      recargar: true,
    });
  });

  it("condiciones desactualizadas (422): se muestra el mensaje y se recargan las condiciones", () => {
    expect(reaccionErrorEvaluacion({ status: 422, code: "CONDICIONES_DESACTUALIZADAS", message: "Las condiciones cambiaron." }).recargar).toBe(
      true
    );
  });
});

describe("qué muestra «Evaluar reporte» (HU-25.1)", () => {
  it("programa sin condiciones: aviso con el texto de S5 (o el literal) y sin formulario que marcar", () => {
    expect(vistaEvaluacion({ condiciones: [], mensajeSinCondiciones: null, evaluacion: null })).toEqual({
      tipo: "sinCondiciones",
      mensaje: SIN_CONDICIONES,
    });
    expect(
      vistaEvaluacion({ condiciones: [], mensajeSinCondiciones: "El programa no tiene condiciones.", evaluacion: null })
    ).toEqual({ tipo: "sinCondiciones", mensaje: "El programa no tiene condiciones." });
  });

  it("sin evaluar muestra el formulario; evaluado, la evaluación en solo lectura", () => {
    expect(vistaEvaluacion({ condiciones: ["Promedio mínimo 14"], evaluacion: null }).tipo).toBe("formulario");
    expect(vistaEvaluacion({ condiciones: ["Promedio mínimo 14"], evaluacion: evaluacion(false) }).tipo).toBe("registrada");
  });
});
