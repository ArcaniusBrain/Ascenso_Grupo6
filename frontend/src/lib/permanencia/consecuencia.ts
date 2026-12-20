import type {
  AplicarConsecuenciaRequest,
  ConsecuenciaAplicadaDto,
  OpcionesConsecuenciaDto,
  ValidacionConsecuenciaRequest,
} from "@/lib/contratos/s4-permanencia";
import { etiquetaEstadoBeca } from "@/lib/becas/presentacion";
import { ordenarPorGravedad, type OpcionConsecuencia } from "@/lib/permanencia/etiquetas";

/** Literal de HU-25.2 E3. */
export const FALTA_SIGUIENTE_PASO = "Indica el siguiente paso para el becario.";
/** Literal de HU-21.1 FA-2: S4 toma una fecha nula como suspensión indefinida, así que se pide marcarlo. */
export const FALTA_FECHA_REVISION = "Indica una fecha de revisión o marca la suspensión como indefinida.";

export interface FormularioConsecuencia {
  consecuencia: string | null;
  siguientePaso: string;
  motivo: string;
  /** `AAAA-MM-DD` o vacío. */
  fechaRevision: string;
  indefinida: boolean;
}

export function formularioVacio(): FormularioConsecuencia {
  return { consecuencia: null, siguientePaso: "", motivo: "", fechaRevision: "", indefinida: false };
}

/** Solo las consecuencias que trae S4 (política vigente y estado de la beca, E8), en orden de gravedad (R41). */
export function opcionesDisponibles(opciones: Pick<OpcionesConsecuenciaDto, "consecuenciasDisponibles">): OpcionConsecuencia[] {
  return ordenarPorGravedad(opciones.consecuenciasDisponibles ?? []);
}

/** El caso ya tiene consecuencia: el formulario se cierra (pregunta abierta 1: una sola por incumplimiento). */
export function casoResuelto(opciones: Pick<OpcionesConsecuenciaDto, "consecuenciaAplicada">): boolean {
  return Boolean(opciones.consecuenciaAplicada);
}

export function esSuspension(form: Pick<FormularioConsecuencia, "consecuencia">): boolean {
  return form.consecuencia === "SUSPENSION";
}

/** La revocación consume un código de un solo uso (HU-22.1, ADR-10); el resto se aplica directo. */
export function requiereCodigo(form: Pick<FormularioConsecuencia, "consecuencia">): boolean {
  return form.consecuencia === "REVOCACION";
}

/**
 * Validación local antes de llamar, solo con literales de la HU. El resto (motivo de la revocación, transición, política)
 * lo decide S4 y se muestra su mensaje tal cual.
 */
export function validarFormulario(form: FormularioConsecuencia): string | null {
  if (!form.siguientePaso.trim()) {
    return FALTA_SIGUIENTE_PASO;
  }
  if (esSuspension(form) && !form.indefinida && !form.fechaRevision) {
    return FALTA_FECHA_REVISION;
  }
  return null;
}

export function cuerpoValidacion(evaluacionId: string, form: FormularioConsecuencia): ValidacionConsecuenciaRequest {
  return {
    evaluacionCumplimientoId: evaluacionId,
    consecuencia: form.consecuencia ?? "",
    siguientePaso: form.siguientePaso.trim(),
    justificacion: form.motivo.trim(),
    fechaRevision: esSuspension(form) && !form.indefinida && form.fechaRevision ? form.fechaRevision : null,
  };
}

export function cuerpoAplicacion(
  evaluacionId: string,
  form: FormularioConsecuencia,
  operationId: string,
  otp: { challengeId: string; codigo: string } | null = null
): AplicarConsecuenciaRequest {
  return { ...cuerpoValidacion(evaluacionId, form), otp: requiereCodigo(form) ? otp : null, operationId };
}

/** Huella de los datos enviados: si no cambian, el reintento conserva el `operationId` (idempotencia de S4). */
export function huellaFormulario(evaluacionId: string, form: FormularioConsecuencia): string {
  return JSON.stringify(cuerpoValidacion(evaluacionId, form));
}

export interface IntentoAplicacion {
  huella: string;
  operationId: string;
}

/** Un `operationId` por intento: el mismo al reintentar con los mismos datos y uno nuevo si cambian. */
export function intentoPara(
  previo: IntentoAplicacion | null,
  huella: string,
  generar: () => string
): IntentoAplicacion {
  return previo && previo.huella === huella ? previo : { huella, operationId: generar() };
}

/** Errores del código de un solo uso: se muestran dentro del panel de confirmación (Figma 10). */
const ERRORES_DE_CODIGO = new Set(["OTP_INVALIDO", "OTP_BLOQUEADO", "OTP_NO_DISPONIBLE", "REVOCACION_NO_CONFIRMADA"]);

export function esErrorDeCodigo(error: { code?: string }): boolean {
  return Boolean(error.code && ERRORES_DE_CODIGO.has(error.code));
}

/**
 * Ante un error al validar o aplicar: el mensaje del sistema tal cual y, con 409 o 422 que no sean del código (E10,
 * FA-6), recargar las opciones para presentar el estado vigente de la beca.
 */
export function reaccionErrorAplicar(error: { status: number; code?: string; message: string }): {
  mensaje: string;
  recargar: boolean;
  enPanel: boolean;
} {
  const enPanel = esErrorDeCodigo(error);
  return { mensaje: error.message, recargar: !enPanel && (error.status === 409 || error.status === 422), enPanel };
}

/** Texto técnico del aviso de éxito (design §6, pregunta abierta 8). */
export function textoExito(resultado: Pick<ConsecuenciaAplicadaDto, "estado">): string {
  return `Consecuencia aplicada. Estado de la beca: ${etiquetaEstadoBeca(resultado.estado)}.`;
}