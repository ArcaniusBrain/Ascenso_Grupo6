import { describe, expect, it } from "vitest";
import { camposDetalle, claveEnPalabras } from "@/lib/linea-tiempo/campos";

/** Pares etiqueta → valor, para comparar sin depender de las claves. */
function pares(detalle: Record<string, string | null>) {
  return camposDetalle(detalle).map((c) => [c.etiqueta, c.valor]);
}

describe("campos del detalle con nombres legibles (design D5)", () => {
  it("Detalle de un desembolso: monto $ 500", () => {
    // Valores como los manda S4 al confirmar un pago (para el coordinador).
    expect(
      pares({
        monto: "500",
        moneda: "USD",
        metodo: "TRANSFERENCIA",
        fecha: "2026-11-15",
        destinatario: "BECARIO",
        resolucionIncidencia: "false",
        descripcionResolucion: null,
      })
    ).toEqual([
      ["Monto", "$ 500"],
      ["Fecha del pago", "15 nov 2026"],
      ["Método de pago", "TRANSFERENCIA"],
      ["Destinatario", "BECARIO"],
      ["Resuelve una incidencia", "No"],
    ]);
  });

  it("Escenario 9: motivo RENOVACION_RECHAZADA → Beca no renovada: renovación rechazada", () => {
    expect(pares({ motivo: "RENOVACION_RECHAZADA" })).toEqual([["Motivo", "Beca no renovada: renovación rechazada"]]);
    expect(pares({ motivo: "SIN_SOLICITUD" })).toEqual([["Motivo", "Beca no renovada: no se solicitó la renovación"]]);
    expect(pares({ motivo: "PAUSA_VENCIDA" })).toEqual([["Motivo", "Pausa vencida sin reactivar"]]);
  });

  it("Motivo de la suspensión para el becario: los campos de la suspensión con Sí o No y fechas", () => {
    expect(pares({ accionRequerida: "Entregar el reporte", fechaRevision: "2027-01-15", indefinida: "false" })).toEqual([
      ["Acción requerida", "Entregar el reporte"],
      ["Fecha de revisión", "15 ene 2027"],
      ["Suspensión indefinida", "No"],
    ]);
  });

  it("el reporte y la evaluación de cumplimiento traducen los códigos de S5", () => {
    expect(pares({ codigoPeriodo: "2026-2", origen: "API_UNIVERSIDAD", tardio: "true" })).toEqual([
      ["Periodo", "2026-2"],
      ["Origen del reporte", "Sistema de la universidad"],
      ["Entregado fuera de plazo", "Sí"],
    ]);
    const evaluacion = camposDetalle({
      codigoPeriodo: "2026-2",
      resultado: "NO_CUMPLE",
      condicionesIncumplidas: '["Promedio mínimo","Asistencia"]',
    });
    expect(evaluacion.map((c) => [c.etiqueta, c.valor])).toEqual([
      ["Periodo", "2026-2"],
      ["Resultado", "No cumple"],
      ["Condiciones incumplidas", "Promedio mínimo, Asistencia"],
    ]);
    expect(evaluacion[2].lista).toEqual(["Promedio mínimo", "Asistencia"]);
  });

  it("la revocación muestra el monto no desembolsado con su moneda", () => {
    expect(pares({ incumplimientoGrave: "true", montoNoDesembolsado: "1500", moneda: "USD" })).toEqual([
      ["Monto no desembolsado", "$ 1.500"],
      ["Incumplimiento grave", "Sí"],
    ]);
  });

  it("el compromiso firmado muestra la fecha con hora en UTC-4", () => {
    expect(pares({ codigoPeriodo: "2026-2", firmadoEnUtc: "2026-08-03T14:05:00Z" })).toEqual([
      ["Periodo", "2026-2"],
      ["Firmado el", "03 ago 2026, 10:05"],
    ]);
  });

  it("una clave o un código desconocidos se muestran tal cual y un valor null no se muestra", () => {
    expect(pares({ siguientePaso: "Reunión con la coordinación", resultado: "PARCIAL", tipo: null, origen: "" })).toEqual([
      ["Resultado", "PARCIAL"],
      ["Siguiente paso", "Reunión con la coordinación"],
    ]);
    expect(claveEnPalabras("fechaIncidenciaUtc")).toBe("Fecha incidencia utc");
    expect(camposDetalle(undefined)).toEqual([]);
  });

  it("una moneda sin monto se muestra como un campo más", () => {
    expect(pares({ moneda: "USD" })).toEqual([["Moneda", "USD"]]);
  });
});
