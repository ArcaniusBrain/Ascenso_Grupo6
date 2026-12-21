import type { TonoFranja } from "@/components/layout/FranjaEstado";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { DetalleOfertaDto, OfertaAceptadaRespuesta } from "@/lib/contratos/s4-ofertas";
import { formatearFechaCorta } from "@/lib/formato";

/**
 * Detalle de la oferta y respuesta del titular (HU-15.1 Escenarios 5 y 6, HU-16.1, HU-16.2; design «Postulante o
 * becario — Mis ofertas y detalle»).
 */

const ROLES_TITULAR = ["POSTULANTE", "BECARIO"];

/** La persona es la titular de la oferta (mismo criterio que S4: su usuario y rol postulante o becario). */
export function esTitularDeOferta(detalle: Pick<DetalleOfertaDto, "postulanteId">, usuarioId: string, roles: readonly string[]): boolean {
  return detalle.postulanteId === usuarioId && roles.some((r) => ROLES_TITULAR.includes(r.trim().toUpperCase()));
}

/** «Aceptar» y «Rechazar» solo para la titular de una oferta pendiente y vigente (S4 lo indica en `puedeResponder`). */
export function opcionesRespuesta(detalle: Pick<DetalleOfertaDto, "puedeResponder" | "postulanteId">, usuarioId: string, roles: readonly string[]): {
  aceptar: boolean;
  rechazar: boolean;
} {
  const puede = detalle.puedeResponder && esTitularDeOferta(detalle, usuarioId, roles);
  return { aceptar: puede, rechazar: puede };
}

export interface SiguientePaso {
  texto: string;
  enlace: { etiqueta: string; href: string };
  tono: TonoFranja;
}

/** Siguiente paso tras aceptar (HU-16.1 Escenarios 1, 2 y 7), con la respuesta ampliada de S4. */
export function siguientePasoTrasAceptar(r: Pick<OfertaAceptadaRespuesta, "becaId" | "estadoBeca" | "siguientePaso">): SiguientePaso {
  if (!r.becaId) {
    return { texto: "Aceptaste la oferta.", enlace: { etiqueta: "Ver mis becas", href: "/becas" }, tono: "logrado" };
  }
  if (r.siguientePaso) {
    return {
      texto: `Tu beca está ${r.estadoBeca ?? "Otorgada"}. El siguiente paso es firmar el compromiso.`,
      enlace: { etiqueta: "Firmar compromiso", href: `/becas/${r.becaId}#compromiso` },
      tono: "logrado",
    };
  }
  return {
    texto: `Tu beca está ${r.estadoBeca ?? "Activa"}.`,
    enlace: { etiqueta: "Ver mi beca", href: `/becas/${r.becaId}` },
    tono: "logrado",
  };
}

/** Lo mínimo de `sessionStorage` que se usa; se inyecta para probar en `node`. */
export interface AlmacenOperaciones {
  getItem(clave: string): string | null;
  setItem(clave: string, valor: string): void;
}

/**
 * `operationId` de la aceptación de una oferta: se guarda por oferta para que, si la respuesta no llega (corte de
 * conexión), el reintento use el mismo y S4 devuelva la misma beca (HU-16.1 Escenario 7). No es un token de sesión.
 */
export function operationIdAceptacion(ofertaId: string, almacen: AlmacenOperaciones | null, generar: () => string): string {
  const clave = `ascenso:aceptar-oferta:${ofertaId}`;
  const guardado = almacen?.getItem(clave);
  if (guardado) {
    return guardado;
  }
  const nuevo = generar();
  almacen?.setItem(clave, nuevo);
  return nuevo;
}

/** El mensaje del sistema tal cual (`ProblemDetails.detail`) o uno genérico si no hay. */
export function mensajeDeError(error: unknown, generico = "No se pudo completar la operación. Intenta de nuevo."): string {
  if (error instanceof ErrorApiAscenso) {
    return error.message;
  }
  return generico;
}

/** Color de la franja del detalle: la oferta pendiente en turquesa; aceptada, verde; el resto, azul. */
export function tonoFranjaOferta(estado: string): TonoFranja {
  const e = estado.trim().toUpperCase();
  if (e === "ACEPTADA") {
    return "logrado";
  }
  return e === "PENDIENTE" ? "proceso" : "inicio";
}

/** Resumen de la franja: «Responde antes del 15/10/2026, 23:59» si está pendiente; si no, nada. */
export function resumenFranjaOferta(detalle: Pick<DetalleOfertaDto, "estado" | "fechaLimite">, esTitular: boolean): string | null {
  if (detalle.estado.toUpperCase() !== "PENDIENTE") {
    return null;
  }
  const fecha = formatearFechaCorta(detalle.fechaLimite);
  return esTitular ? `Responde antes del ${fecha}, 23:59` : `Pendiente de respuesta hasta el ${fecha}, 23:59`;
}

/** Texto de interfaz del panel «Qué sigue» según el estado visible. */
export function textoQueSigue(detalle: Pick<DetalleOfertaDto, "estado" | "fechaLimite" | "mensajeEstado" | "exigeCompromiso">, esTitular: boolean): string {
  const fecha = formatearFechaCorta(detalle.fechaLimite);
  switch (detalle.estado.toUpperCase()) {
    case "PENDIENTE":
      return esTitular
        ? `Acepta o rechaza la oferta antes del ${fecha} a las 23:59 (hora de Venezuela). ${
            detalle.exigeCompromiso
              ? "Al aceptar, tu beca queda Otorgada hasta que firmes el compromiso."
              : "Al aceptar, tu beca queda Activa."
          }`
        : `La oferta espera la respuesta de la persona hasta el ${fecha} a las 23:59 (hora de Venezuela).`;
    case "ACEPTADA":
      return esTitular ? "Aceptaste esta oferta. Abre tu beca para ver el siguiente paso." : "La persona aceptó esta oferta.";
    case "RECHAZADA":
      return esTitular ? "Rechazaste esta oferta." : "La persona rechazó esta oferta.";
    case "EXPIRADA":
      return detalle.mensajeEstado ?? `Esta oferta expiró el ${fecha}.`;
    default:
      return detalle.estado;
  }
}
