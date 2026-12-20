import type { ProblemaLeido } from "@/lib/gestion-estado-beca/errores";

/**
 * Revocación en pasos (HU-22.1, R4a–R4c, R42; design D5):
 * `formulario → validando → codigo → confirmando → hecha`, con salidas `bloqueada` (tercer intento fallido, FA-7) y
 * `conflicto` (la beca cambió: se cierra y se recarga). El panel de código (`ConfirmacionConCodigo`) solo se conecta.
 */
export type FaseRevocacion = "formulario" | "validando" | "codigo" | "confirmando" | "hecha" | "bloqueada" | "conflicto";

export interface EstadoRevocacion {
  fase: FaseRevocacion;
  motivo: string;
  incumplimientoGrave: boolean;
  /** Mensaje del sistema tal cual. */
  error: string | null;
  /** Desafío al que pertenece `operationId`: un código nuevo lleva un `operationId` nuevo. */
  challengeId: string | null;
  operationId: string | null;
}

export type AccionRevocacion =
  | { tipo: "editar"; motivo?: string; incumplimientoGrave?: boolean }
  | { tipo: "validar" }
  | { tipo: "validada" }
  | { tipo: "validacionFallida"; mensaje: string }
  | { tipo: "confirmar"; challengeId: string; nuevoOperationId: string }
  | { tipo: "confirmada" }
  | { tipo: "confirmacionFallida"; problema: ProblemaLeido }
  | { tipo: "reiniciar" };

export const ESTADO_INICIAL_REVOCACION: EstadoRevocacion = {
  fase: "formulario",
  motivo: "",
  incumplimientoGrave: false,
  error: null,
  challengeId: null,
  operationId: null,
};

/** Nota fija antes de pedir el código (regla de HU-22.1; texto propuesto). */
export const ADVERTENCIA_DEFINITIVA = "La revocación es definitiva: la beca no vuelve a activarse.";

/** Textos de respaldo si el sistema no trae `detail` (los de S4 son los literales de la HU). */
export const RESPALDO_CODIGO_INVALIDO = "El código no es válido. Solicita uno nuevo.";
export const RESPALDO_BLOQUEADO =
  "Superaste los 3 intentos fallidos para esta operación. Debes esperar 1 hora antes de volver a intentarlo.";
export const RESPALDO_NO_DISPONIBLE = "No se pudo verificar el código. Intenta de nuevo en unos minutos.";
export const RESPALDO_NO_CONFIRMADA = "No se pudo completar la revocación. Solicita un código nuevo e inténtalo otra vez.";
export const RESPALDO_GENERICO = "No se pudo completar la revocación. Intenta de nuevo.";

export interface FalloRevocacion {
  fase: "codigo" | "bloqueada" | "conflicto";
  mensaje: string;
  /** El código ya se consumió (R42): el siguiente intento necesita un código y un `operationId` nuevos. */
  descartarCodigo: boolean;
}

/** Qué hacer ante cada respuesta de error de `POST /revocar`, por `status` y `code` (design D5). */
export function interpretarFalloRevocacion(p: ProblemaLeido): FalloRevocacion {
  const code = p.code?.toUpperCase() ?? null;
  if (p.status === 429 || code === "OTP_BLOQUEADO") {
    return { fase: "bloqueada", mensaje: p.detail ?? RESPALDO_BLOQUEADO, descartarCodigo: true };
  }
  if (code === "REVOCACION_NO_CONFIRMADA") {
    return { fase: "codigo", mensaje: p.detail ?? RESPALDO_NO_CONFIRMADA, descartarCodigo: true };
  }
  if (code === "OTP_INVALIDO") {
    return { fase: "codigo", mensaje: p.detail ?? RESPALDO_CODIGO_INVALIDO, descartarCodigo: false };
  }
  if (p.status === 503 || code === "OTP_NO_DISPONIBLE") {
    return { fase: "codigo", mensaje: p.detail ?? RESPALDO_NO_DISPONIBLE, descartarCodigo: false };
  }
  if (p.status === 409 || p.status === 403 || p.status === 404) {
    return { fase: "conflicto", mensaje: p.detail ?? RESPALDO_GENERICO, descartarCodigo: true };
  }
  return { fase: "codigo", mensaje: p.detail ?? RESPALDO_GENERICO, descartarCodigo: false };
}

export function reducirRevocacion(estado: EstadoRevocacion, accion: AccionRevocacion): EstadoRevocacion {
  switch (accion.tipo) {
    case "editar":
      if (estado.fase !== "formulario") {
        return estado;
      }
      return {
        ...estado,
        motivo: accion.motivo ?? estado.motivo,
        incumplimientoGrave: accion.incumplimientoGrave ?? estado.incumplimientoGrave,
        error: null,
      };
    case "validar":
      return estado.fase === "formulario" ? { ...estado, fase: "validando", error: null } : estado;
    case "validada":
      return estado.fase === "validando" ? { ...estado, fase: "codigo", error: null } : estado;
    case "validacionFallida":
      // HU-22.1 E4 y E7: no se pasa al código; el mensaje del sistema queda en la ventana.
      return estado.fase === "validando" ? { ...estado, fase: "formulario", error: accion.mensaje } : estado;
    case "confirmar": {
      if (estado.fase !== "codigo") {
        return estado;
      }
      return {
        ...estado,
        fase: "confirmando",
        error: null,
        challengeId: accion.challengeId,
        operationId: siguienteOperationId(estado, accion.challengeId, accion.nuevoOperationId),
      };
    }
    case "confirmada":
      return estado.fase === "confirmando" ? { ...estado, fase: "hecha", error: null } : estado;
    case "confirmacionFallida": {
      if (estado.fase !== "confirmando") {
        return estado;
      }
      const fallo = interpretarFalloRevocacion(accion.problema);
      return {
        ...estado,
        fase: fallo.fase,
        error: fallo.mensaje,
        challengeId: fallo.descartarCodigo ? null : estado.challengeId,
        operationId: fallo.descartarCodigo ? null : estado.operationId,
      };
    }
    case "reiniciar":
      return ESTADO_INICIAL_REVOCACION;
  }
}

/**
 * `operationId` del envío: reintentar con el mismo código reutiliza el anterior (idempotencia en S4); un código nuevo,
 * o uno descartado tras `REVOCACION_NO_CONFIRMADA`, estrena `nuevo`.
 */
export function siguienteOperationId(estado: EstadoRevocacion, challengeId: string, nuevo: string): string {
  return estado.challengeId === challengeId && estado.operationId !== null ? estado.operationId : nuevo;
}

/** «Continuar» solo desde el formulario; bloqueada no permite seguir (FA-7). */
export function puedeContinuar(estado: EstadoRevocacion): boolean {
  return estado.fase === "formulario";
}

export function panelCodigoAbierto(estado: EstadoRevocacion): boolean {
  return estado.fase === "codigo" || estado.fase === "confirmando" || estado.fase === "hecha";
}
