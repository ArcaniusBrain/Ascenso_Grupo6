import type { DatosPagoDto, GuardarDatosPagoRequest } from "@/lib/contratos/s4-desembolsos";

/** Motivo de la consulta de Finanzas, que queda en la bitácora de lectura (HU-20.3 Escenario 6; D6). */
export const MOTIVO_CONSULTA_FINANZAS = "Consulta para pagar desde la beca";

export const MENSAJE_SIN_DATOS_TITULAR = "Aún no registraste tus datos de pago.";

/** Campos del formulario (HU-20.3; Anexo B #7: los que implementa el backend). Banco y tipo de cuenta, texto libre. */
export interface FormularioDatosPago {
  titular: string;
  cedulaTitular: string;
  banco: string;
  tipoCuenta: string;
  numeroCuenta: string;
  telefonoPagoMovil: string;
  bancoPagoMovil: string;
}

/**
 * Formulario inicial. El número de cuenta NUNCA se precarga (solo se conoce enmascarado); los demás datos se
 * proponen desde los vigentes para que el becario solo cambie lo necesario.
 */
export function formularioDatosPagoInicial(vigentes: DatosPagoDto | null, nombreTitular: string | null): FormularioDatosPago {
  return {
    titular: vigentes?.titular ?? nombreTitular ?? "",
    cedulaTitular: vigentes?.cedulaTitular ?? "",
    banco: vigentes?.banco ?? "",
    tipoCuenta: vigentes?.tipoCuenta ?? "",
    numeroCuenta: "",
    telefonoPagoMovil: vigentes?.telefonoPagoMovil ?? "",
    bancoPagoMovil: vigentes?.bancoPagoMovil ?? "",
  };
}

/** Borra el número de cuenta del estado al enviar o cancelar (D6). */
export function sinNumeroDeCuenta(form: FormularioDatosPago): FormularioDatosPago {
  return { ...form, numeroCuenta: "" };
}

const OBLIGATORIOS: { campo: keyof FormularioDatosPago; mensaje: string }[] = [
  { campo: "titular", mensaje: "Indica el titular de la cuenta." },
  { campo: "banco", mensaje: "Indica el banco." },
  { campo: "tipoCuenta", mensaje: "Indica el tipo de cuenta." },
  { campo: "numeroCuenta", mensaje: "Indica el número de cuenta." },
];

/** Errores por campo antes de pedir el código; vacío si se puede continuar. */
export function validarDatosPago(form: FormularioDatosPago): Partial<Record<keyof FormularioDatosPago, string>> {
  const errores: Partial<Record<keyof FormularioDatosPago, string>> = {};
  for (const { campo, mensaje } of OBLIGATORIOS) {
    if (form[campo].trim().length === 0) {
      errores[campo] = mensaje;
    }
  }
  return errores;
}

/**
 * Lo que muestra el paso del código: se fija al pedirlo (modo y terminación de la cuenta) para que no cambie al
 * confirmar, cuando la consulta pasa a «datos» y el número de cuenta se borra del estado (D6).
 */
export interface ConfirmacionDatosPago {
  modificar: boolean;
  resumen: { etiqueta: string; valor: string }[];
}

export function confirmacionDatosPago(form: FormularioDatosPago, modificar: boolean): ConfirmacionDatosPago {
  return {
    modificar,
    resumen: [
      { etiqueta: "Titular", valor: form.titular.trim() },
      { etiqueta: "Banco", valor: form.banco.trim() },
      { etiqueta: "Tipo de cuenta", valor: form.tipoCuenta.trim() },
      { etiqueta: "Cuenta", valor: `terminada en ${form.numeroCuenta.replace(/\D/g, "").slice(-4)}` },
    ],
  };
}

const opcional = (v: string) => (v.trim().length > 0 ? v.trim() : null);

export function crearCuerpoDatosPago(
  form: FormularioDatosPago,
  operationId: string,
  challengeId: string,
  codigo: string
): GuardarDatosPagoRequest {
  return {
    titular: form.titular.trim(),
    cedulaTitular: opcional(form.cedulaTitular),
    banco: form.banco.trim(),
    tipoCuenta: form.tipoCuenta.trim(),
    numeroCuenta: form.numeroCuenta.replace(/[\s-]/g, ""),
    telefonoPagoMovil: opcional(form.telefonoPagoMovil),
    bancoPagoMovil: opcional(form.bancoPagoMovil),
    operationId,
    otp: { challengeId, codigo },
  };
}

/** Resultado de la consulta: un `404` significa «sin datos» (D6), no un error. */
export type ConsultaDatosPago =
  | { tipo: "datos"; datos: DatosPagoDto }
  | { tipo: "sinDatos"; mensaje: string }
  | { tipo: "error"; mensaje: string };

export function interpretarConsulta(
  r: { ok: true; datos: DatosPagoDto } | { ok: false; status: number; mensaje: string }
): ConsultaDatosPago {
  if (r.ok) {
    return { tipo: "datos", datos: r.datos };
  }
  return r.status === 404 ? { tipo: "sinDatos", mensaje: r.mensaje } : { tipo: "error", mensaje: r.mensaje };
}

/** Sin datos registrados, una beca Revocada o Concluida no ofrece «Registrar» (HU-20.3 Escenarios 4 y 5; D6). */
export function puedeRegistrar(estadoBeca: string): boolean {
  const e = estadoBeca.trim().toUpperCase();
  return e !== "REVOCADA" && e !== "CONCLUIDA";
}

/** Qué ofrece la vista del titular: registrar, modificar, o nada con el motivo del sistema. */
export function accionTitular(
  consulta: ConsultaDatosPago,
  estadoBeca: string
): { tipo: "registrar" } | { tipo: "modificar" } | { tipo: "ninguna"; motivo: string | null } {
  if (consulta.tipo === "datos") {
    return consulta.datos.puedeModificar
      ? { tipo: "modificar" }
      : { tipo: "ninguna", motivo: consulta.datos.motivoNoModificable ?? null };
  }
  if (consulta.tipo === "sinDatos") {
    return puedeRegistrar(estadoBeca) ? { tipo: "registrar" } : { tipo: "ninguna", motivo: null };
  }
  return { tipo: "ninguna", motivo: null };
}
