import { describe, expect, it } from "vitest";
import { MENSAJE_LECTURA_NO_DISPONIBLE, interpretarRespuestaLineaTiempo } from "@/lib/linea-tiempo/errores";

function problema(status: number, detail?: string, code?: string) {
  return { status, ok: false, bodyText: JSON.stringify({ status, detail, code }) };
}

describe("respuestas de S6 para la línea de tiempo (design D6)", () => {
  it("una respuesta correcta trae los datos", () => {
    const r = interpretarRespuestaLineaTiempo<{ total: number }>({ status: 200, ok: true, bodyText: '{"total":7}' });
    expect(r).toEqual({ tipo: "ok", datos: { total: 7 } });
  });

  it("sin sesión lleva a iniciar sesión", () => {
    expect(interpretarRespuestaLineaTiempo(problema(401, "Se requiere usuario autenticado."))).toEqual({ tipo: "login" });
  });

  it("Escenario 6: beca de otra persona sin eventos, con el mensaje del sistema tal cual", () => {
    const r = interpretarRespuestaLineaTiempo(
      problema(404, "La beca no existe o no tienes acceso a su línea de tiempo.", "LINEA_TIEMPO_NO_ENCONTRADA")
    );
    expect(r).toEqual({ tipo: "aviso", mensaje: "La beca no existe o no tienes acceso a su línea de tiempo.", tono: "info" });
    expect("datos" in r).toBe(false);
  });

  it("Escenario 8: programa ajeno sin eventos", () => {
    const r = interpretarRespuestaLineaTiempo(problema(404, "El evento no existe o no tienes acceso a él."));
    expect(r).toEqual({ tipo: "aviso", mensaje: "El evento no existe o no tienes acceso a él.", tono: "info" });
  });

  it("un rol sin acceso ve el 403 de S6 como alerta", () => {
    expect(
      interpretarRespuestaLineaTiempo(problema(403, "No tienes permiso para consultar la línea de tiempo de becas."))
    ).toEqual({ tipo: "aviso", mensaje: "No tienes permiso para consultar la línea de tiempo de becas.", tono: "alerta" });
  });

  it("Lectura no disponible: La información no está disponible en este momento. Intenta más tarde.", () => {
    expect(interpretarRespuestaLineaTiempo(problema(503, MENSAJE_LECTURA_NO_DISPONIBLE, "LECTURA_NO_DISPONIBLE"))).toEqual({
      tipo: "aviso",
      mensaje: "La información no está disponible en este momento. Intenta más tarde.",
      tono: "info",
    });
    // Error de red (el BFF no llegó a S6) o respuesta sin detalle: el mismo mensaje de lectura.
    expect(
      interpretarRespuestaLineaTiempo(problema(503, "No se pudo conectar con el servicio de ASCENSO.", "BACKEND_NO_DISPONIBLE"))
    ).toMatchObject({ mensaje: MENSAJE_LECTURA_NO_DISPONIBLE });
    expect(interpretarRespuestaLineaTiempo({ status: 502, ok: false, bodyText: "" })).toMatchObject({
      mensaje: MENSAJE_LECTURA_NO_DISPONIBLE,
    });
  });

  it("una página inválida muestra el mensaje de validación de S6", () => {
    expect(interpretarRespuestaLineaTiempo(problema(400, "La página debe ser mayor o igual a 1."))).toMatchObject({
      mensaje: "La página debe ser mayor o igual a 1.",
    });
  });
});
