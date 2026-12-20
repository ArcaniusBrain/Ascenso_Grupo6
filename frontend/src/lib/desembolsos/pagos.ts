import { formatearFechaCorta, formatearMoneda } from "@/lib/formato";
import { textoDestinatario, type DesembolsoVista } from "@/lib/desembolsos/estados";
import type {
  ConfirmarPagoRequest,
  MarcarIncidenciaRequest,
  RegistrarPagoRequest,
  ResolverDesembolsoRequest,
  TipoIncidencia,
} from "@/lib/contratos/s4-desembolsos";

/** Literales de las HU (iguales a `MensajesBeca` de S4). */
export const MENSAJE_METODO_OBLIGATORIO = "Indica el método del desembolso."; // HU-20.1 Escenario 10
export const MENSAJE_TIPO_INCIDENCIA = "Indica si el desembolso fue fallido o devuelto."; // HU-20.2 FA-1
export const MENSAJE_DESCRIPCION_RESOLUCION = "Describe cómo se resolvió el desembolso."; // HU-20.2 FA-2
export const MENSAJE_MONTO_INVALIDO = "Indica un monto mayor que cero.";
export const MENSAJE_FECHA_OBLIGATORIA = "Indica la fecha del pago.";

/**
 * Uno por apertura del panel, reutilizado en los reintentos de esa apertura: si la red repite la petición, el backend
 * devuelve el mismo resultado (D3, paso 4).
 */
export function nuevoOperationId(): string {
  return crypto.randomUUID();
}

function destinatarioApi(d: Pick<DesembolsoVista, "destinatario">): "becario" | "universidad" {
  return d.destinatario === "Universidad" ? "universidad" : "becario";
}

function aMonto(texto: string): number {
  return Number(texto.trim().replace(/\s/g, "").replace(",", "."));
}

export interface FormularioPago {
  fecha: string;
  monto: string;
  metodo: string;
}

/** Valores por defecto: la fecha prevista y el monto del desembolso (D3, paso 1). */
export function formularioPagoInicial(d: Pick<DesembolsoVista, "fechaPrevista" | "monto">): FormularioPago {
  return { fecha: d.fechaPrevista, monto: String(d.monto), metodo: "" };
}

type Resultado<T> = { ok: true; cuerpo: T } | { ok: false; errores: Partial<Record<string, string>> };

function validarPago(form: FormularioPago): Partial<Record<keyof FormularioPago, string>> {
  const errores: Partial<Record<keyof FormularioPago, string>> = {};
  if (!/^\d{4}-\d{2}-\d{2}$/.test(form.fecha.trim())) {
    errores.fecha = MENSAJE_FECHA_OBLIGATORIA;
  }
  const monto = aMonto(form.monto);
  if (!Number.isFinite(monto) || monto <= 0) {
    errores.monto = MENSAJE_MONTO_INVALIDO;
  }
  if (form.metodo.trim().length === 0) {
    errores.metodo = MENSAJE_METODO_OBLIGATORIO;
  }
  return errores;
}

/** Registro del pago (HU-20.1 paso 2): el destinatario es el del calendario, de solo lectura. */
export function crearCuerpoRegistro(
  form: FormularioPago,
  d: Pick<DesembolsoVista, "destinatario" | "moneda">,
  operationId: string
): Resultado<RegistrarPagoRequest> {
  const errores = validarPago(form);
  if (Object.keys(errores).length > 0) {
    return { ok: false, errores };
  }
  return {
    ok: true,
    cuerpo: {
      fecha: form.fecha.trim(),
      monto: aMonto(form.monto),
      moneda: d.moneda,
      metodo: form.metodo.trim(),
      destinatario: destinatarioApi(d),
      operationId,
    },
  };
}

export function crearCuerpoConfirmacion(
  desembolsoId: string,
  pagoId: string,
  operationId: string,
  challengeId: string,
  codigo: string
): ConfirmarPagoRequest {
  return { desembolsoId, pagoId, operationId, otp: { challengeId, codigo } };
}

/** Resumen del panel «Confirmar desembolso» (Figma 10): Becario, Monto, Fecha y método, Destinatario. */
export function resumenConfirmacion(
  d: Pick<DesembolsoVista, "becarioNombre" | "destinatario" | "destinatarioNombre">,
  pago: { fecha: string; monto: number; moneda: string; metodo: string }
): { etiqueta: string; valor: string }[] {
  return [
    { etiqueta: "Becario", valor: d.becarioNombre },
    { etiqueta: "Monto", valor: formatearMoneda(pago.monto, pago.moneda) },
    { etiqueta: "Fecha y método", valor: `${formatearFechaCorta(pago.fecha)}, ${pago.metodo}` },
    { etiqueta: "Destinatario", valor: textoDestinatario(d) },
  ];
}

/** Marca de incidencia (HU-20.2): sin tipo no se envía (FA-1). */
export function crearCuerpoMarca(
  tipo: TipoIncidencia | null,
  operationId: string
): { ok: true; cuerpo: MarcarIncidenciaRequest } | { ok: false; error: string } {
  if (tipo !== "Fallido" && tipo !== "Devuelto") {
    return { ok: false, error: MENSAJE_TIPO_INCIDENCIA };
  }
  return { ok: true, cuerpo: { tipo, operationId } };
}

export interface FormularioResolucion extends FormularioPago {
  descripcion: string;
}

export function formularioResolucionInicial(d: Pick<DesembolsoVista, "monto">, hoy: string): FormularioResolucion {
  return { descripcion: "", fecha: hoy, monto: String(d.monto), metodo: "" };
}

/**
 * Valida la resolución ANTES de pedir el código: sin descripción no se pide (HU-20.2 FA-2, Escenario 3). Devuelve los
 * errores por campo, o null si se puede pasar al código.
 */
export function validarResolucion(form: FormularioResolucion): Partial<Record<keyof FormularioResolucion, string>> | null {
  const errores: Partial<Record<keyof FormularioResolucion, string>> = validarPago(form);
  if (form.descripcion.trim().length === 0) {
    errores.descripcion = MENSAJE_DESCRIPCION_RESOLUCION;
  }
  return Object.keys(errores).length > 0 ? errores : null;
}

/** Un solo `POST /resolver` con el formulario y el código (D4). */
export function crearCuerpoResolucion(
  form: FormularioResolucion,
  d: Pick<DesembolsoVista, "destinatario" | "moneda">,
  operationId: string,
  challengeId: string,
  codigo: string
): ResolverDesembolsoRequest {
  return {
    descripcionResolucion: form.descripcion.trim(),
    fechaNuevoPago: form.fecha.trim(),
    montoNuevoPago: aMonto(form.monto),
    moneda: d.moneda,
    metodoNuevoPago: form.metodo.trim(),
    destinatario: destinatarioApi(d),
    operationId,
    otp: { challengeId, codigo },
  };
}
