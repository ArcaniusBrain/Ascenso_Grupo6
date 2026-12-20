import { describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import {
  crearSolicitudDesafio,
  estadoInicial,
  mensajeDeError,
  puedeConfirmar,
  reducirConfirmacion,
  type EstadoConfirmacion,
} from "@/lib/otp/confirmacion";

const desafio = { challengeId: "c1", expiraEnUtc: "2026-12-15T12:15:00Z" };

function aplicar(...acciones: Parameters<typeof reducirConfirmacion>[1][]): EstadoConfirmacion {
  return acciones.reduce(reducirConfirmacion, estadoInicial());
}

describe("confirmación con código de un solo uso", () => {
  it("la persona elige el canal antes de pedir el código (R4a)", () => {
    const estado = aplicar({ tipo: "elegirCanal", canal: "SMS" }, { tipo: "pedirCodigo" });
    expect(estado.canal).toBe("SMS");
    expect(estado.fase).toBe("pidiendoCodigo");
  });

  it("solo confirma con el desafío pedido y los 6 dígitos", () => {
    const sinCompletar = aplicar({ tipo: "pedirCodigo" }, { tipo: "codigoEnviado", desafio }, { tipo: "escribir", codigo: "72a3" });
    expect(sinCompletar.codigo).toBe("723");
    expect(puedeConfirmar(sinCompletar)).toBe(false);
    expect(reducirConfirmacion(sinCompletar, { tipo: "confirmar" }).fase).toBe("esperandoCodigo");

    const completo = reducirConfirmacion(sinCompletar, { tipo: "escribir", codigo: "7231459" });
    expect(completo.codigo).toBe("723145");
    expect(reducirConfirmacion(completo, { tipo: "confirmar" }).fase).toBe("confirmando");
  });

  it("un código incorrecto conserva el mensaje del sistema y deja reintentar", () => {
    const estado = aplicar(
      { tipo: "pedirCodigo" },
      { tipo: "codigoEnviado", desafio },
      { tipo: "escribir", codigo: "000000" },
      { tipo: "confirmar" },
      { tipo: "fallo", mensaje: "El código no es válido o ya venció." }
    );
    expect(estado.fase).toBe("esperandoCodigo");
    expect(estado.error).toBe("El código no es válido o ya venció.");
    expect(estado.codigo).toBe("");
  });

  it("si falla al pedir el código vuelve a la elección del canal", () => {
    const estado = aplicar({ tipo: "pedirCodigo" }, { tipo: "fallo", mensaje: "No se pudo enviar el código." });
    expect(estado.fase).toBe("elegirCanal");
  });

  it("envía la operación y el canal como texto", () => {
    expect(crearSolicitudDesafio("REVOCAR_BECA", "b1", "CORREO")).toEqual({
      operacion: "REVOCAR_BECA",
      resourceId: "b1",
      canal: "CORREO",
    });
  });

  it("muestra el detalle del error del sistema tal cual", () => {
    expect(mensajeDeError(new ErrorApiAscenso({ status: 422, detail: "El código venció." }))).toBe("El código venció.");
    expect(mensajeDeError("raro")).toBe("No se pudo completar la operación. Intenta de nuevo.");
  });
});
