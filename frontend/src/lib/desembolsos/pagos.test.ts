import { describe, expect, it } from "vitest";
import {
  MENSAJE_DESCRIPCION_RESOLUCION,
  MENSAJE_METODO_OBLIGATORIO,
  MENSAJE_TIPO_INCIDENCIA,
  crearCuerpoConfirmacion,
  crearCuerpoMarca,
  crearCuerpoRegistro,
  crearCuerpoResolucion,
  formularioPagoInicial,
  formularioResolucionInicial,
  nuevoOperationId,
  resumenConfirmacion,
  validarResolucion,
} from "@/lib/desembolsos/pagos";
import {
  estadoInicial,
  reducirConfirmacion,
  type EstadoConfirmacion,
} from "@/lib/otp/confirmacion";

const luis = {
  becarioNombre: "Luis Pérez",
  destinatario: "Becario" as const,
  destinatarioNombre: "Luis Pérez",
  moneda: "USD",
  fechaPrevista: "2026-10-01",
  monto: 300,
};

describe("registro y confirmación de pagos (HU-20.1)", () => {
  it("Pago directo al becario: usa la fecha y el monto del desembolso y el destinatario del calendario", () => {
    const form = { ...formularioPagoInicial(luis), metodo: "transferencia bancaria" };
    const r = crearCuerpoRegistro(form, luis, "op-1");

    expect(r).toEqual({
      ok: true,
      cuerpo: { fecha: "2026-10-01", monto: 300, moneda: "USD", metodo: "transferencia bancaria", destinatario: "becario", operationId: "op-1" },
    });
    expect(crearCuerpoRegistro(form, { ...luis, destinatario: "Universidad" }, "op-1").ok && "universidad").toBe("universidad");
  });

  it("Falta el método (HU-20.1 Escenario 10): muestra el literal y no registra", () => {
    const r = crearCuerpoRegistro(formularioPagoInicial(luis), luis, "op-1");
    expect(r).toEqual({ ok: false, errores: { metodo: MENSAJE_METODO_OBLIGATORIO } });
    expect(MENSAJE_METODO_OBLIGATORIO).toBe("Indica el método del desembolso.");
  });

  it("arma la confirmación con el código y el resumen de Figma 10", () => {
    expect(crearCuerpoConfirmacion("d1", "p1", "op-1", "ch-1", "123456")).toEqual({
      desembolsoId: "d1",
      pagoId: "p1",
      operationId: "op-1",
      otp: { challengeId: "ch-1", codigo: "123456" },
    });
    const resumen = resumenConfirmacion(
      { becarioNombre: "María Rodríguez", destinatario: "Universidad", destinatarioNombre: "UCAB" },
      { fecha: "2026-12-15", monto: 500, moneda: "USD", metodo: "transferencia" }
    );
    expect(resumen.map((r) => r.etiqueta)).toEqual(["Becario", "Monto", "Fecha y método", "Destinatario"]);
    expect(resumen[1].valor).toBe("$ 500");
    expect(resumen[3].valor).toBe("Universidad: UCAB");
  });

  it("Código reutilizado o vencido y Confirmación doble: el mensaje del sistema se muestra tal cual y se pide un código nuevo (R42)", () => {
    let estado: EstadoConfirmacion = estadoInicial();
    estado = reducirConfirmacion(estado, { tipo: "codigoEnviado", desafio: { challengeId: "ch", expiraEnUtc: "2026-12-15T15:00:00Z" } });
    estado = reducirConfirmacion(estado, { tipo: "escribir", codigo: "123456" });
    estado = reducirConfirmacion(estado, { tipo: "confirmar" });

    const invalido = reducirConfirmacion(estado, { tipo: "fallo", mensaje: "El código no es válido. No se confirmó el desembolso." });
    expect(invalido.error).toBe("El código no es válido. No se confirmó el desembolso.");
    expect(invalido.codigo).toBe("");

    const doble = reducirConfirmacion(estado, { tipo: "fallo", mensaje: "Este desembolso ya fue confirmado." });
    expect(doble.error).toBe("Este desembolso ya fue confirmado.");
    expect(doble.fase).toBe("esperandoCodigo");
  });

  it("un operationId por apertura del panel", () => {
    const a = nuevoOperationId();
    const b = nuevoOperationId();
    expect(a).toMatch(/^[0-9a-f-]{36}$/);
    expect(a).not.toBe(b);
  });
});

describe("incidencias y resolución (HU-20.2)", () => {
  it("Falta indicar el tipo (HU-20.2 Escenario 7): no guarda la marca", () => {
    expect(crearCuerpoMarca(null, "op")).toEqual({ ok: false, error: MENSAJE_TIPO_INCIDENCIA });
    expect(MENSAJE_TIPO_INCIDENCIA).toBe("Indica si el desembolso fue fallido o devuelto.");
    expect(crearCuerpoMarca("Fallido", "op")).toEqual({ ok: true, cuerpo: { tipo: "Fallido", operationId: "op" } });
  });

  it("Resolución sin descripción (HU-20.2 Escenario 3): no pide el código", () => {
    const form = { ...formularioResolucionInicial(luis, "2026-10-03"), metodo: "transferencia bancaria" };
    expect(validarResolucion(form)).toEqual({ descripcion: MENSAJE_DESCRIPCION_RESOLUCION });
    expect(MENSAJE_DESCRIPCION_RESOLUCION).toBe("Describe cómo se resolvió el desembolso.");
  });

  it("Resolución confirmada (HU-20.2 Escenario 2): un solo cuerpo con el formulario y el código", () => {
    const form = {
      ...formularioResolucionInicial(luis, "2026-10-03"),
      descripcion: " Se corrigió la cuenta y se transfirió de nuevo ",
      metodo: "transferencia bancaria",
    };
    expect(validarResolucion(form)).toBeNull();
    expect(crearCuerpoResolucion(form, luis, "op-2", "ch-2", "654321")).toEqual({
      descripcionResolucion: "Se corrigió la cuenta y se transfirió de nuevo",
      fechaNuevoPago: "2026-10-03",
      montoNuevoPago: 300,
      moneda: "USD",
      metodoNuevoPago: "transferencia bancaria",
      destinatario: "becario",
      operationId: "op-2",
      otp: { challengeId: "ch-2", codigo: "654321" },
    });
  });
});
