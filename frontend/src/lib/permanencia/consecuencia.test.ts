import { describe, expect, it } from "vitest";
import {
  FALTA_FECHA_REVISION,
  FALTA_SIGUIENTE_PASO,
  casoResuelto,
  cuerpoAplicacion,
  formularioVacio,
  huellaFormulario,
  intentoPara,
  opcionesDisponibles,
  reaccionErrorAplicar,
  requiereCodigo,
  textoExito,
  validarFormulario,
  type FormularioConsecuencia,
} from "@/lib/permanencia/consecuencia";

const form = (cambios: Partial<FormularioConsecuencia>): FormularioConsecuencia => ({ ...formularioVacio(), ...cambios });

describe("aplicar la consecuencia de un incumplimiento (HU-25.2)", () => {
  it("E1: llamado de atención: se aplica directo, sin código", () => {
    const f = form({ consecuencia: "LLAMADO_ATENCION", siguientePaso: "Entregar el reporte a tiempo el próximo periodo" });
    expect(validarFormulario(f)).toBeNull();
    expect(requiereCodigo(f)).toBe(false);
    expect(cuerpoAplicacion("e1", f, "op-1")).toEqual({
      evaluacionCumplimientoId: "e1",
      consecuencia: "LLAMADO_ATENCION",
      siguientePaso: "Entregar el reporte a tiempo el próximo periodo",
      justificacion: "",
      fechaRevision: null,
      otp: null,
      operationId: "op-1",
    });
  });

  it("E2: suspensión con fecha de revisión 15/03/2027; sin fecha ni «indefinida» no se envía", () => {
    const sinFecha = form({ consecuencia: "SUSPENSION", siguientePaso: "Presentar plan de recuperación académica" });
    expect(validarFormulario(sinFecha)).toBe(FALTA_FECHA_REVISION);
    expect(validarFormulario({ ...sinFecha, indefinida: true })).toBeNull();
    expect(cuerpoAplicacion("e1", { ...sinFecha, indefinida: true, fechaRevision: "2027-03-15" }, "op").fechaRevision).toBeNull();

    const conFecha = { ...sinFecha, fechaRevision: "2027-03-15" };
    expect(validarFormulario(conFecha)).toBeNull();
    expect(cuerpoAplicacion("e1", conFecha, "op").fechaRevision).toBe("2027-03-15");
    expect(textoExito({ estado: "SUSPENDIDA" })).toBe("Consecuencia aplicada. Estado de la beca: Suspendida.");
  });

  it("E3: sin siguiente paso no se aplica y se muestra el literal", () => {
    expect(validarFormulario(form({ consecuencia: "SUSPENSION", siguientePaso: "   " }))).toBe(FALTA_SIGUIENTE_PASO);
    expect(FALTA_SIGUIENTE_PASO).toBe("Indica el siguiente paso para el becario.");
  });

  it("E8: si la política ya no contempla «Revocación», no se ofrece; el resto va en orden de gravedad", () => {
    expect(opcionesDisponibles({ consecuenciasDisponibles: ["SUSPENSION", "LLAMADO_ATENCION"] }).map((o) => o.etiqueta)).toEqual([
      "Llamado de atención",
      "Suspensión",
    ]);
  });

  it("E10: transición ya no válida (409 o 422): mensaje del sistema y recargar el estado vigente", () => {
    expect(reaccionErrorAplicar({ status: 409, code: "BECA_EN_ESTADO_FINAL", message: "La beca está revocada." })).toEqual({
      mensaje: "La beca está revocada.",
      recargar: true,
      enPanel: false,
    });
    expect(reaccionErrorAplicar({ status: 422, code: "TRANSICION_INVALIDA", message: "No se puede suspender." }).recargar).toBe(true);
  });

  it("E11: revocación directa de una beca Activa: se ofrece sin pasar por la suspensión y pide código", () => {
    const opciones = opcionesDisponibles({ consecuenciasDisponibles: ["LLAMADO_ATENCION", "SUSPENSION", "REVOCACION"] });
    expect(opciones.map((o) => o.codigo)).toContain("REVOCACION");
    const f = form({ consecuencia: "REVOCACION", siguientePaso: "Postular de nuevo", motivo: "Promedio de 9 en dos periodos" });
    expect(requiereCodigo(f)).toBe(true);
    expect(cuerpoAplicacion("e1", f, "op", { challengeId: "ch", codigo: "123456" }).otp).toEqual({ challengeId: "ch", codigo: "123456" });
  });

  it("E7 y E12: código incorrecto o vencido: el mensaje va en el panel y el estado mostrado no cambia", () => {
    const r = reaccionErrorAplicar({ status: 422, code: "OTP_INVALIDO", message: "El código no es válido. Solicita uno nuevo." });
    expect(r).toEqual({ mensaje: "El código no es válido. Solicita uno nuevo.", recargar: false, enPanel: true });
  });

  it("HU-22.1 FA-2: la revocación sin motivo la rechaza la validación de S4 antes de pedir el código", () => {
    // El motivo vacío no se valida en local: S4 responde «Debes documentar el motivo de la revocación.» al validar
    // y la vista no abre el panel de código.
    const f = form({ consecuencia: "REVOCACION", siguientePaso: "Postular de nuevo" });
    expect(validarFormulario(f)).toBeNull();
    const r = reaccionErrorAplicar({ status: 422, code: "MOTIVO_REVOCACION_OBLIGATORIO", message: "Debes documentar el motivo de la revocación." });
    expect(r.enPanel).toBe(false);
    expect(r.mensaje).toBe("Debes documentar el motivo de la revocación.");
  });

  it("el `operationId` se conserva al reintentar con los mismos datos y se renueva si cambian", () => {
    let n = 0;
    const generar = () => `op-${++n}`;
    const f = form({ consecuencia: "LLAMADO_ATENCION", siguientePaso: "Paso" });
    const primero = intentoPara(null, huellaFormulario("e1", f), generar);
    expect(intentoPara(primero, huellaFormulario("e1", f), generar).operationId).toBe("op-1");
    expect(intentoPara(primero, huellaFormulario("e1", { ...f, siguientePaso: "Otro" }), generar).operationId).toBe("op-2");
  });

  it("un caso con consecuencia aplicada cierra el formulario (pregunta abierta 1)", () => {
    expect(casoResuelto({ consecuenciaAplicada: "SUSPENSION" })).toBe(true);
    expect(casoResuelto({ consecuenciaAplicada: null })).toBe(false);
  });
});
