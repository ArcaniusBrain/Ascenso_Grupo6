import { ErrorApiAscenso } from "@/lib/bff/client";

/** Operaciones sensibles que exigen código de un solo uso (S1, ADR-10). Se envían como texto (design §12). */
export type OperacionSensible =
  | "CONFIRMAR_PAGO"
  | "RESOLVER_PAGO"
  | "MODIFICAR_DATOS_PAGO"
  | "REVOCAR_BECA"
  | "APLICAR_CONSECUENCIA_REVOCATORIA";

/** Canal por el que llega el código; lo elige la persona (R4a). */
export type CanalCodigo = "CORREO" | "SMS";

export const LONGITUD_CODIGO = 6;

export const NOTA_REGISTRO_DECISIONES =
  "La confirmación queda en el registro de decisiones con tu usuario, la fecha y la hora.";

export interface SolicitudDesafio {
  operacion: OperacionSensible;
  resourceId: string;
  canal: CanalCodigo;
}

export interface DesafioOtp {
  challengeId: string;
  expiraEnUtc: string;
}

export type FaseConfirmacion = "elegirCanal" | "pidiendoCodigo" | "esperandoCodigo" | "confirmando" | "confirmado";

export interface EstadoConfirmacion {
  fase: FaseConfirmacion;
  canal: CanalCodigo;
  desafio: DesafioOtp | null;
  codigo: string;
  error: string | null;
}

export type AccionConfirmacion =
  | { tipo: "elegirCanal"; canal: CanalCodigo }
  | { tipo: "pedirCodigo" }
  | { tipo: "codigoEnviado"; desafio: DesafioOtp }
  | { tipo: "escribir"; codigo: string }
  | { tipo: "confirmar" }
  | { tipo: "confirmado" }
  | { tipo: "fallo"; mensaje: string }
  | { tipo: "reiniciar" };

export function estadoInicial(canal: CanalCodigo = "CORREO"): EstadoConfirmacion {
  return { fase: "elegirCanal", canal, desafio: null, codigo: "", error: null };
}

/**
 * Flujo de la confirmación con código (Figma 10): elegir el canal, pedir el código, escribirlo y confirmar. Un fallo
 * vuelve a la fase desde la que se puede reintentar y conserva el mensaje del sistema tal cual.
 */
export function reducirConfirmacion(estado: EstadoConfirmacion, accion: AccionConfirmacion): EstadoConfirmacion {
  switch (accion.tipo) {
    case "elegirCanal":
      return estado.fase === "elegirCanal" ? { ...estado, canal: accion.canal } : estado;
    case "pedirCodigo":
      return { ...estado, fase: "pidiendoCodigo", codigo: "", error: null };
    case "codigoEnviado":
      return { ...estado, fase: "esperandoCodigo", desafio: accion.desafio, codigo: "", error: null };
    case "escribir":
      return { ...estado, codigo: accion.codigo.replace(/\D/g, "").slice(0, LONGITUD_CODIGO), error: null };
    case "confirmar":
      return puedeConfirmar(estado) ? { ...estado, fase: "confirmando", error: null } : estado;
    case "confirmado":
      return { ...estado, fase: "confirmado", error: null };
    case "fallo":
      return {
        ...estado,
        fase: estado.desafio ? "esperandoCodigo" : "elegirCanal",
        codigo: "",
        error: accion.mensaje,
      };
    case "reiniciar":
      return estadoInicial(estado.canal);
  }
}

export function puedeConfirmar(estado: EstadoConfirmacion): boolean {
  return estado.fase === "esperandoCodigo" && estado.desafio !== null && estado.codigo.length === LONGITUD_CODIGO;
}

export function crearSolicitudDesafio(
  operacion: OperacionSensible,
  recursoId: string,
  canal: CanalCodigo
): SolicitudDesafio {
  return { operacion, resourceId: recursoId, canal };
}

/**
 * «Vale 15 minutos.» (Figma 10): los minutos salen de la vigencia que devuelve S1 al enviar el código, no de un valor
 * fijo. Devuelve null si la fecha no se puede leer o ya venció.
 */
export function textoVigencia(expiraEnUtc: string, ahoraMs: number): string | null {
  const expira = Date.parse(expiraEnUtc);
  if (!Number.isFinite(expira)) {
    return null;
  }
  const minutos = Math.round((expira - ahoraMs) / 60000);
  if (minutos <= 0) {
    return null;
  }
  return minutos === 1 ? "Vale 1 minuto." : `Vale ${minutos} minutos.`;
}

/** Texto a mostrar ante un error: el del sistema tal cual, o uno genérico si no hay respuesta. */
export function mensajeDeError(error: unknown): string {
  if (error instanceof ErrorApiAscenso || error instanceof Error) {
    return error.message;
  }
  return "No se pudo completar la operación. Intenta de nuevo.";
}
