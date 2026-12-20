import type { EmitirOfertaRequest } from "@/lib/contratos/s4-ofertas";

/**
 * Generar oferta desde la bandeja del coordinador (HU-15.1; design D5 y D6). La autoridad es S4: aquí solo se evita
 * enviar una fecha ya vencida y se conserva el mismo `operationId` en los reintentos.
 */

/** Diferencia fija de la zona de negocio (UTC-4, R20; Venezuela no cambia de horario). */
const DESFASE_NEGOCIO_MS = -4 * 60 * 60 * 1000;

/** Fecha de hoy en UTC-4 (`AAAA-MM-DD`). */
export function hoyEnNegocio(ahora: Date): string {
  return new Date(ahora.getTime() + DESFASE_NEGOCIO_MS).toISOString().slice(0, 10);
}

/** Texto de interfaz: la fecha es obligatoria. */
export const FECHA_LIMITE_OBLIGATORIA = "Indica la fecha límite de aceptación.";
/** Literal de S4 (`EmitirOfertaHandler`). */
export const FECHA_LIMITE_VENCIDA = "La fecha límite de aceptación de la oferta ya está vencida.";
/** Texto de interfaz bajo el campo de fecha (R20). */
export const NOTA_FECHA_LIMITE = "La oferta vence a las 23:59 (hora de Venezuela, UTC-4) de ese día.";

/** Error de la fecha límite o null si se puede enviar: hoy vale (vence hoy a las 23:59 UTC-4); ayer no. */
export function validarFechaLimite(fecha: string, ahora: Date): string | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(fecha)) {
    return FECHA_LIMITE_OBLIGATORIA;
  }
  return fecha < hoyEnNegocio(ahora) ? FECHA_LIMITE_VENCIDA : null;
}

/**
 * Monto total de la revisión previa: el monto fijo por periodo del programa por su duración (respuesta 32: la oferta
 * compromete toda la duración). Solo se muestra; el monto que reserva S2 es el que vale.
 */
export function montoTotalPrograma(montoPorPeriodo: number, duracionPeriodos: number): number {
  return montoPorPeriodo * duracionPeriodos;
}

/** El mismo `operationId` mientras el modal siga abierto (un doble clic o un reintento no emite dos ofertas). */
export function operationIdDelIntento(actual: string | null, generar: () => string): string {
  return actual ?? generar();
}

/** Cuerpo de `POST /api/v1/ofertas`: sin código de un solo uso (HU-15.1 Escenario 12). */
export function cuerpoEmision(postulacionId: string, fechaLimite: string, operationId: string): EmitirOfertaRequest {
  return { postulacionId, fechaLimite, operationId };
}
