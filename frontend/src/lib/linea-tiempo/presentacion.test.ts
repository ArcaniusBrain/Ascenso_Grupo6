import { describe, expect, it } from "vitest";
import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";
import {
  filaEstado,
  nombreAccesibleFila,
  ordenCronologico,
  textoActor,
  textoFila,
  tituloJustificacion,
} from "@/lib/linea-tiempo/presentacion";

function evento(parcial: Partial<EventoLineaTiempoDto> & Pick<EventoLineaTiempoDto, "tipo" | "etiqueta">): EventoLineaTiempoDto {
  return {
    eventoId: parcial.eventoId ?? `${parcial.tipo}-${parcial.ocurridoEn ?? "x"}`,
    ocurridoEn: "2026-09-01T10:00:00-04:00",
    categoria: "OTRO",
    detalle: {},
    ...parcial,
  };
}

describe("filas de la línea de tiempo (design D4)", () => {
  it("Desembolso confirmado, $ 500", () => {
    const pago = evento({
      tipo: "PAGO_CONFIRMADO",
      etiqueta: "Desembolso confirmado",
      categoria: "DESEMBOLSO",
      detalle: { monto: "500", moneda: "USD", fecha: "2026-11-15" },
      ocurridoEn: "2026-11-15T10:32:00-04:00",
    });
    expect(textoFila(pago)).toBe("Desembolso confirmado, $ 500");
    expect(nombreAccesibleFila(pago)).toBe("Desembolso confirmado, $ 500, 15 nov 2026. Ver detalle");
  });

  it("un evento a las 23:30 de UTC-4 conserva su día en la fila (R20, fechas de `lib/formato.ts`)", () => {
    const tarde = evento({ tipo: "OFERTA_ACEPTADA", etiqueta: "Otorgamiento", ocurridoEn: "2026-11-15T23:30:00-04:00" });
    expect(nombreAccesibleFila(tarde)).toBe("Otorgamiento, 15 nov 2026. Ver detalle");
  });

  it("el reporte académico lleva su periodo y un evento sin complemento solo su etiqueta", () => {
    expect(textoFila(evento({ tipo: "REPORTE_ACADEMICO", etiqueta: "Reporte académico", detalle: { codigoPeriodo: "2026-2" } }))).toBe(
      "Reporte académico, periodo 2026-2"
    );
    expect(textoFila(evento({ tipo: "OFERTA_ACEPTADA", etiqueta: "Otorgamiento", detalle: { periodo: "2026-2" } }))).toBe(
      "Otorgamiento, periodo 2026-2"
    );
    expect(textoFila(evento({ tipo: "SUSPENSION", etiqueta: "Suspensión", detalle: { monto: null } }))).toBe("Suspensión");
  });

  it("Pausa rechazada: se muestra la etiqueta, no la categoría", () => {
    const rechazada = evento({ tipo: "PAUSA", etiqueta: "Pausa rechazada", categoria: "SUSPENSION" });
    expect(textoFila(rechazada)).toBe("Pausa rechazada");
    expect(textoFila(rechazada)).not.toContain("SUSPENSION");
  });

  it("Escenario 2: solo el otorgamiento", () => {
    const otorgamiento = evento({ tipo: "OFERTA_ACEPTADA", etiqueta: "Otorgamiento", categoria: "OTORGAMIENTO" });
    expect(ordenCronologico([otorgamiento]).map(textoFila)).toEqual(["Otorgamiento"]);
  });

  it("Escenario 4: cuatro eventos de la sección en orden cronológico", () => {
    // S6 responde con orden=desc (el más reciente primero); la sección los muestra del más antiguo al más reciente.
    const desc = [
      evento({ tipo: "SUSPENSION", etiqueta: "Suspensión", ocurridoEn: "2026-11-20T09:00:00-04:00" }),
      evento({ tipo: "PAGO_CONFIRMADO", etiqueta: "Desembolso confirmado", ocurridoEn: "2026-10-15T09:00:00-04:00" }),
      evento({ tipo: "PAGO_CONFIRMADO", etiqueta: "Desembolso confirmado", ocurridoEn: "2026-09-15T09:00:00-04:00" }),
      evento({ tipo: "OFERTA_ACEPTADA", etiqueta: "Otorgamiento", ocurridoEn: "2026-08-02T09:00:00-04:00" }),
    ];
    const cronologico = ordenCronologico(desc);
    expect(cronologico.map((e) => e.tipo)).toEqual(["OFERTA_ACEPTADA", "PAGO_CONFIRMADO", "PAGO_CONFIRMADO", "SUSPENSION"]);
    expect(cronologico.map((e) => Date.parse(e.ocurridoEn))).toEqual(
      [...cronologico.map((e) => Date.parse(e.ocurridoEn))].sort((a, b) => a - b)
    );
    // No cambia la respuesta original.
    expect(desc[0].tipo).toBe("SUSPENSION");
  });

  it("Escenario 5: mismos eventos para becario y coordinador, con la misma fecha y el mismo tipo en cada fila", () => {
    const paraCoordinador = evento({
      tipo: "PAGO_CONFIRMADO",
      etiqueta: "Desembolso confirmado",
      categoria: "DESEMBOLSO",
      detalle: { monto: "500", moneda: "USD", metodo: "TRANSFERENCIA" },
      justificacion: "Pago del mes",
      actorRol: "FINANZAS",
    });
    const paraBecario = evento({
      tipo: "PAGO_CONFIRMADO",
      etiqueta: "Desembolso confirmado",
      categoria: "DESEMBOLSO",
      detalle: { monto: "500", moneda: "USD" },
    });
    expect(nombreAccesibleFila(paraBecario)).toBe(nombreAccesibleFila(paraCoordinador));
  });
});

describe("detalle del evento (design D5)", () => {
  it("el estado se llama «Estado del pago» en los desembolsos y «Estado de la beca» en el resto", () => {
    expect(filaEstado({ categoria: "DESEMBOLSO", estadoNuevo: "Confirmado", estadoAnterior: "Registrado" })).toEqual({
      etiqueta: "Estado del pago",
      nuevo: { texto: "Confirmado", tono: "neutro" },
      anterior: { texto: "Registrado", tono: "neutro" },
    });
    expect(filaEstado({ categoria: "SUSPENSION", estadoNuevo: "SUSPENDIDA" })).toEqual({
      etiqueta: "Estado de la beca",
      nuevo: { texto: "Suspendida", tono: "alerta" },
      anterior: null,
    });
    expect(filaEstado({ categoria: "CAMBIO_ESTADO", estadoNuevo: "Revocada" })?.nuevo.tono).toBe("peligro");
    expect(filaEstado({ categoria: "OTRO", estadoNuevo: null })).toBeNull();
  });

  it("la justificación se titula «Motivo» en la suspensión y en el paso a Inactiva", () => {
    expect(tituloJustificacion({ tipo: "SUSPENSION" })).toBe("Motivo");
    expect(tituloJustificacion({ tipo: "INACTIVACION" })).toBe("Motivo");
    expect(tituloJustificacion({ tipo: "REVOCACION" })).toBe("Justificación");
  });

  it("quién registró se muestra con nombre legible o «Sistema»", () => {
    expect(textoActor("Sistema")).toBe("Sistema");
    expect(textoActor("COORDINADOR")).toBe("Coordinación del programa");
    expect(textoActor("Dirección")).toBe("Dirección");
    expect(textoActor("ROL_NUEVO")).toBe("ROL_NUEVO");
  });
});
