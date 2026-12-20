import { describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { AccionBecaDto, SuspensionVigentePrograma } from "@/lib/contratos/s4-gestion-estado";
import { armarAccionesGestion } from "@/lib/gestion-estado-beca/acciones";
import { estadoBandeja, ordenarBandeja, revisionDeFila } from "@/lib/gestion-estado-beca/bandeja";
import { leerProblema, mensajeDe, muestraDatos, problemaDeError } from "@/lib/gestion-estado-beca/errores";
import {
  ESTADO_INICIAL_REVOCACION,
  RESPALDO_CODIGO_INVALIDO,
  interpretarFalloRevocacion,
  panelCodigoAbierto,
  puedeContinuar,
  reducirRevocacion,
  type EstadoRevocacion,
} from "@/lib/gestion-estado-beca/revocacion";
import {
  TEXTO_INDEFINIDA_BECARIO,
  TEXTO_INDEFINIDA_COORDINADOR,
  armarSolicitudSuspension,
  debeMostrarSuspensionBecario,
  formatearFechaRevision,
  textoRevision,
} from "@/lib/gestion-estado-beca/suspension";

const MOTIVO_NO_ACTIVA = "Solo una beca activa puede suspenderse.";
const MOTIVO_NO_SUSPENDIDA = "La beca no está suspendida.";
const MOTIVO_PAUSA = "La beca está en pausa: usa la reactivación tras pausa.";
const MOTIVO_NO_REVOCA = "La beca no puede revocarse en su estado actual.";
const MOTIVO_CONCLUIDA = "Una beca concluida no se reactiva.";

function acciones(...lista: [AccionBecaDto["accion"], boolean, string?][]): AccionBecaDto[] {
  return lista.map(([accion, disponible, motivo]) => ({ accion, disponible, motivoNoDisponible: motivo ?? null }));
}

describe("acciones del coordinador (design D3)", () => {
  it("Activa: Suspender y Revocar, con Revocar en peligro y al final", () => {
    const r = armarAccionesGestion(
      acciones(["Revocar", true], ["Suspender", true], ["Reanudar", false, MOTIVO_NO_SUSPENDIDA], ["ReactivarTrasPausa", false, "x"]),
      "Activa"
    );
    expect(r.botones.map((b) => [b.accion, b.variante])).toEqual([
      ["Suspender", "secundario"],
      ["Revocar", "peligro"],
    ]);
    expect(r.notas).toEqual([]);
  });

  it("HU-21.1 E8: Suspendida, Reanudar y Revocar sin notas", () => {
    const r = armarAccionesGestion(
      acciones(["Suspender", false, "La beca ya está suspendida."], ["Reanudar", true], ["Revocar", true]),
      "Suspendida"
    );
    expect(r.botones.map((b) => b.accion)).toEqual(["Reanudar", "Revocar"]);
    expect(r.notas).toEqual([]);
  });

  it("HU-21.2 E3: en pausa, Revocar y la nota de la reactivación tras pausa", () => {
    const r = armarAccionesGestion(
      acciones(["Suspender", false, "La beca ya está suspendida."], ["Reanudar", false, MOTIVO_PAUSA], ["Revocar", true], ["ReactivarTrasPausa", true]),
      "Suspendida"
    );
    expect(r.botones.map((b) => b.accion)).toEqual(["Revocar"]);
    expect(r.notas).toEqual([MOTIVO_PAUSA]);
  });

  it("HU-21.1 E4 y HU-22.1 E8: Otorgada, sin botones y con las notas", () => {
    const r = armarAccionesGestion(
      acciones(["Suspender", false, MOTIVO_NO_ACTIVA], ["Reanudar", false, MOTIVO_NO_SUSPENDIDA], ["Revocar", false, MOTIVO_NO_REVOCA]),
      "Otorgada"
    );
    expect(r.botones).toEqual([]);
    expect(r.notas).toEqual([MOTIVO_NO_ACTIVA, MOTIVO_NO_SUSPENDIDA, MOTIVO_NO_REVOCA]);
  });

  it("HU-21.2 E4 y E5, HU-22.1 E5 y E9: Revocada y Concluida, con notas sin repetir", () => {
    const concluida = armarAccionesGestion(
      acciones(["Suspender", false, MOTIVO_CONCLUIDA], ["Reanudar", false, MOTIVO_CONCLUIDA], ["Revocar", false, ` ${MOTIVO_CONCLUIDA} `]),
      "Concluida"
    );
    expect(concluida.botones).toEqual([]);
    expect(concluida.notas).toEqual([MOTIVO_CONCLUIDA]);

    const revocada = armarAccionesGestion(
      acciones(["Suspender", false, MOTIVO_NO_ACTIVA], ["Reanudar", false, MOTIVO_NO_ACTIVA], ["Revocar", false, null as unknown as string]),
      "Revocada"
    );
    expect(revocada.notas).toEqual([MOTIVO_NO_ACTIVA]);
  });

  it("ReactivarTrasPausa se ignora: es del bloque de pausas", () => {
    const r = armarAccionesGestion(acciones(["ReactivarTrasPausa", true]), "Suspendida");
    expect(r.botones).toEqual([]);
  });
});

describe("suspensión (HU-21.1, design D4)", () => {
  it("indefinida envía fechaRevision null aunque se haya escrito una fecha: nunca ambas", () => {
    expect(
      armarSolicitudSuspension({ motivo: "M", accionRequerida: "A", fechaRevision: "2026-11-15", indefinida: true })
    ).toEqual({ motivo: "M", accionRequerida: "A", fechaRevision: null, indefinida: true });
  });

  it("con fecha la envía tal cual; sin fecha ni indefinida, S4 responde el mensaje de HU-21.1 E2", () => {
    expect(armarSolicitudSuspension({ motivo: "M", accionRequerida: "A", fechaRevision: "2026-11-15", indefinida: false }).fechaRevision).toBe(
      "2026-11-15"
    );
    expect(armarSolicitudSuspension({ motivo: "", accionRequerida: "", fechaRevision: " ", indefinida: false })).toEqual({
      motivo: "",
      accionRequerida: "",
      fechaRevision: null,
      indefinida: false,
    });
  });

  it("formatea la fecha de revisión sin depender de la zona horaria del proceso", () => {
    expect(formatearFechaRevision("2026-11-15")).toBe("15/11/2026");
    expect(formatearFechaRevision("otra")).toBe("otra");

    // Con una zona al oeste de UTC, `new Date("2026-11-15")` daría el día 14; partir el texto no se corre.
    const anterior = process.env.TZ;
    try {
      for (const zona of ["America/Caracas", "Pacific/Honolulu", "Asia/Tokyo"]) {
        process.env.TZ = zona;
        expect(formatearFechaRevision("2026-11-15")).toBe("15/11/2026");
      }
      process.env.TZ = "America/Caracas";
      expect(new Date("2026-11-15").getDate()).toBe(14);
    } finally {
      process.env.TZ = anterior;
    }
  });

  it("HU-21.1 E5: la indefinida se dice con su frase según quién la lee", () => {
    expect(textoRevision({ fechaRevision: null, indefinida: true })).toBe(TEXTO_INDEFINIDA_BECARIO);
    expect(textoRevision({ fechaRevision: null, indefinida: true }, "coordinador")).toBe(TEXTO_INDEFINIDA_COORDINADOR);
    expect(textoRevision({ fechaRevision: "2026-11-15", indefinida: false })).toBe("15/11/2026");
  });

  it("«Tu suspensión» no se pinta con una pausa ni con la beca Activa", () => {
    expect(debeMostrarSuspensionBecario("Suspendida", { tipo: "SUSPENSION" })).toBe(true);
    expect(debeMostrarSuspensionBecario("Suspendida", { tipo: "PAUSA" })).toBe(false);
    expect(debeMostrarSuspensionBecario("Activa", { tipo: "SUSPENSION" })).toBe(false);
    expect(debeMostrarSuspensionBecario("Suspendida", null)).toBe(false);
  });
});

function confirmando(base: Partial<EstadoRevocacion> = {}): EstadoRevocacion {
  let e = reducirRevocacion({ ...ESTADO_INICIAL_REVOCACION, ...base }, { tipo: "editar", motivo: "Retiro de la universidad" });
  e = reducirRevocacion(e, { tipo: "validar" });
  e = reducirRevocacion(e, { tipo: "validada" });
  return reducirRevocacion(e, { tipo: "confirmar", challengeId: "c1", nuevoOperationId: "op1" });
}

describe("revocación (HU-22.1, design D5)", () => {
  it("HU-22.1 E4 y E7: un 422 de la validación no pasa al código y conserva el mensaje literal", () => {
    const literal = "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero.";
    let e = reducirRevocacion(ESTADO_INICIAL_REVOCACION, { tipo: "editar", motivo: "Retiro de la universidad" });
    e = reducirRevocacion(e, { tipo: "validar" });
    e = reducirRevocacion(e, { tipo: "validacionFallida", mensaje: literal });
    expect(e.fase).toBe("formulario");
    expect(e.error).toBe(literal);
    expect(panelCodigoAbierto(e)).toBe(false);
    expect(puedeContinuar(e)).toBe(true);
  });

  it("HU-22.1 E1: 204 → código → 200 → hecha", () => {
    let e = confirmando();
    expect(e.fase).toBe("confirmando");
    expect(e.operationId).toBe("op1");
    e = reducirRevocacion(e, { tipo: "confirmada" });
    expect(e.fase).toBe("hecha");
  });

  it("HU-22.1 E3: OTP_INVALIDO vuelve al código con el mensaje y reutiliza el operationId con el mismo código", () => {
    let e = reducirRevocacion(confirmando(), {
      tipo: "confirmacionFallida",
      problema: { status: 422, code: "OTP_INVALIDO", detail: null },
    });
    expect(e.fase).toBe("codigo");
    expect(e.error).toBe(RESPALDO_CODIGO_INVALIDO);
    e = reducirRevocacion(e, { tipo: "confirmar", challengeId: "c1", nuevoOperationId: "op2" });
    expect(e.operationId).toBe("op1");
    e = reducirRevocacion({ ...e, fase: "codigo" }, { tipo: "confirmar", challengeId: "c2", nuevoOperationId: "op3" });
    expect(e.operationId).toBe("op3");
  });

  it("FA-7: el 429 bloquea; no se puede continuar ni confirmar", () => {
    const literal = "Superaste los 3 intentos fallidos para esta operación. Debes esperar 1 hora antes de volver a intentarlo.";
    const e = reducirRevocacion(confirmando(), {
      tipo: "confirmacionFallida",
      problema: { status: 429, code: "OTP_BLOQUEADO", detail: literal },
    });
    expect(e.fase).toBe("bloqueada");
    expect(e.error).toBe(literal);
    expect(puedeContinuar(e)).toBe(false);
    expect(panelCodigoAbierto(e)).toBe(false);
    expect(reducirRevocacion(e, { tipo: "confirmar", challengeId: "c1", nuevoOperationId: "x" })).toBe(e);
  });

  it("R42: REVOCACION_NO_CONFIRMADA descarta el código y renueva el operationId", () => {
    let e = reducirRevocacion(confirmando(), {
      tipo: "confirmacionFallida",
      problema: { status: 409, code: "REVOCACION_NO_CONFIRMADA", detail: "No se pudo completar la revocación." },
    });
    expect(e.fase).toBe("codigo");
    expect(e.challengeId).toBeNull();
    e = reducirRevocacion(e, { tipo: "confirmar", challengeId: "c1", nuevoOperationId: "op9" });
    expect(e.operationId).toBe("op9");
  });

  it("503 vuelve al código; 409 de estado cierra por conflicto", () => {
    expect(interpretarFalloRevocacion({ status: 503, code: "OTP_NO_DISPONIBLE", detail: "S1 caído" })).toEqual({
      fase: "codigo",
      mensaje: "S1 caído",
      descartarCodigo: false,
    });
    const conflicto = interpretarFalloRevocacion({
      status: 409,
      code: "CONCURRENCIA_BECA",
      detail: "La beca fue modificada por otro usuario. Recarga e intenta nuevamente.",
    });
    expect(conflicto.fase).toBe("conflicto");
    expect(conflicto.mensaje).toBe("La beca fue modificada por otro usuario. Recarga e intenta nuevamente.");
  });
});

function fila(parcial: Partial<SuspensionVigentePrograma>): SuspensionVigentePrograma {
  return {
    becaId: "b",
    programaId: "p",
    postulanteId: "x",
    suspensionId: "s",
    motivo: "M",
    accionRequerida: "A",
    fechaRevision: null,
    indefinida: false,
    inicioUtc: "2026-10-01T13:00:00Z",
    revisionAlcanzada: false,
    ...parcial,
  };
}

describe("bandeja de suspensiones (HU-21.3)", () => {
  it("ordena pendientes por fecha, luego programadas por fecha y al final las indefinidas", () => {
    const filas = [
      fila({ becaId: "indef", indefinida: true }),
      fila({ becaId: "prog-2", fechaRevision: "2026-12-20" }),
      fila({ becaId: "pend-2", fechaRevision: "2026-11-15", revisionAlcanzada: true }),
      fila({ becaId: "prog-1", fechaRevision: "2026-12-01" }),
      fila({ becaId: "pend-1", fechaRevision: "2026-11-01", revisionAlcanzada: true }),
    ];
    expect(ordenarBandeja(filas).map((f) => f.becaId)).toEqual(["pend-1", "pend-2", "prog-1", "prog-2", "indef"]);
  });

  it("HU-21.3 E1, E3 y E5: etiqueta y tono de la columna Revisión", () => {
    expect(revisionDeFila(fila({ fechaRevision: "2026-11-15", revisionAlcanzada: true }))).toEqual({
      texto: "Revisión pendiente",
      tono: "alerta",
    });
    expect(revisionDeFila(fila({ fechaRevision: "2026-11-15" }))).toEqual({ texto: "Programada", tono: "neutro" });
    // Una indefinida nunca se marca pendiente, aunque llegara marcada.
    expect(revisionDeFila(fila({ indefinida: true, revisionAlcanzada: true }))).toEqual({ texto: "Indefinida", tono: "neutro" });
  });

  it("un 403 no muestra filas, solo el mensaje del sistema", () => {
    const mensaje = "Solo el coordinador del programa de esta beca puede gestionarla.";
    expect(estadoBandeja({ ok: false, status: 403, mensaje })).toEqual({ filas: [], error: mensaje, pendientes: 0 });
    const ok = estadoBandeja({ ok: true, datos: [fila({ fechaRevision: "2026-11-15", revisionAlcanzada: true }), fila({ indefinida: true })] });
    expect(ok.pendientes).toBe(1);
    expect(ok.error).toBeNull();
  });
});

describe("errores del sistema", () => {
  it("lee detail y code de un ProblemDetails", () => {
    expect(leerProblema(404, JSON.stringify({ detail: "La beca no tiene una suspensión vigente.", code: "SUSPENSION_NO_VIGENTE" }))).toEqual({
      status: 404,
      code: "SUSPENSION_NO_VIGENTE",
      detail: "La beca no tiene una suspensión vigente.",
    });
    expect(leerProblema(500, "")).toEqual({ status: 500, code: null, detail: null });
    expect(leerProblema(502, "<html>")).toEqual({ status: 502, code: null, detail: null });
  });

  it("convierte el error del cliente del BFF y elige el respaldo sin detail", () => {
    const p = problemaDeError(new ErrorApiAscenso({ status: 422, code: "OTP_INVALIDO", detail: "El código no es válido. Solicita uno nuevo." }));
    expect(p).toEqual({ status: 422, code: "OTP_INVALIDO", detail: "El código no es válido. Solicita uno nuevo." });
    expect(mensajeDe({ status: 0, code: null, detail: null }, "respaldo")).toBe("respaldo");
    expect(problemaDeError("x")).toEqual({ status: 0, code: null, detail: null });
  });

  it("401 y 403 no muestran datos", () => {
    expect(muestraDatos(403)).toBe(false);
    expect(muestraDatos(401)).toBe(false);
    expect(muestraDatos(404)).toBe(true);
  });
});
