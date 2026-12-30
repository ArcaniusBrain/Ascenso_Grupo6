/**
 * Reglas puras de presentación, etiquetas, tonos, validaciones previas y fechas UTC-4
 * para Convocatorias y Postulaciones (RF-01 a RF-05). Sin dependencias de React ni navegador
 * salvo la conversión explícita de `File` a Base64.
 */

import type { TonoEstado } from "@/components/ui/Estado";
import type { TonoFranja } from "@/components/layout/FranjaEstado";
import { formatearFechaCorta, formatearFechaHora } from "@/lib/formato";
import type {
  CargarDocumentoRequest,
  CicloPostulacionDto,
  CondicionMatricula,
  CriterioElegibilidadDto,
  DocumentoCargadoDto,
  DocumentoRequeridoDto,
  EstadoDocumentoCargado,
  EstadoPostulacion,
  MotivoRetiro,
  OperadorCriterio,
  PerfilPostulanteDto,
  TipoCriterioElegibilidad,
  VentanaCicloDto,
} from "@/lib/contratos/s3";

export const MENSAJE_SIN_CONVOCATORIAS = "No hay convocatorias publicadas en este momento.";
export const MENSAJE_SIN_RETIROS = "No hay postulaciones retiradas en este ciclo.";
export const MENSAJE_RETIRO_EN_EVALUACION = "Tu postulación ya está en evaluación. No se puede retirar.";
export const MENSAJE_ERROR_CARGA_DOCUMENTO = "No pudimos guardar el documento. Intenta de nuevo.";
export const MENSAJE_SIN_CICLOS_COORDINADOR =
  "Aún no hay ciclos de postulación creados para tus programas asignados.";
export const MENSAJE_SIN_POSTULACIONES_COORDINADOR =
  "No hay postulaciones registradas para el filtro seleccionado.";
export const MENSAJE_SIN_POSTULACIONES_POSTULANTE =
  "Todavía no has enviado ninguna postulación.";
export const MENSAJE_COMPLETANDO_REGISTRO =
  "Tu perfil inicial se está completando en el sistema. Espera unos segundos y vuelve a intentar.";

export interface EtiquetaEstado {
  texto: string;
  tono: TonoEstado;
}

const ESTADOS_POSTULACION: Record<EstadoPostulacion, EtiquetaEstado> = {
  Recibida: { texto: "Recibida", tono: "info" },
  EnVerificacion: { texto: "En verificación", tono: "acento" },
  EnEvaluacion: { texto: "En evaluación", tono: "acento" },
  NoElegible: { texto: "No elegible", tono: "alerta" },
  Otorgada: { texto: "Otorgada", tono: "exito" },
  Rechazada: { texto: "Rechazada", tono: "peligro" },
  Retirada: { texto: "Retirada", tono: "neutro" },
};

const ESTADOS_DOCUMENTO: Record<EstadoDocumentoCargado, EtiquetaEstado> = {
  Faltante: { texto: "Faltante", tono: "alerta" },
  Cargado: { texto: "Cargado", tono: "info" },
  Validado: { texto: "Validado", tono: "exito" },
  Rechazado: { texto: "Rechazado", tono: "peligro" },
};

const ETIQUETAS_TIPO_CRITERIO: Record<TipoCriterioElegibilidad, string> = {
  PROMEDIO_MINIMO: "Promedio mínimo",
  CARRERA_ESPECIFICA: "Carrera específica",
  UMBRAL_INGRESO: "Umbral de ingreso",
};

const ETIQUETAS_OPERADOR: Record<OperadorCriterio, string> = {
  MAYOR_O_IGUAL: "≥",
  MENOR_O_IGUAL: "≤",
  IGUAL: "=",
  EN_LISTA: "en lista",
};

const ETIQUETAS_MOTIVO_RETIRO: Record<MotivoRetiro, string> = {
  Voluntario: "Retiro voluntario",
  OfertaRechazada: "Oferta rechazada",
  OfertaExpirada: "Oferta expirada",
};

export function estadoPostulacionVisual(estado: EstadoPostulacion): EtiquetaEstado {
  return ESTADOS_POSTULACION[estado] ?? { texto: estado, tono: "neutro" };
}

export function estadoDocumentoVisual(estado: EstadoDocumentoCargado): EtiquetaEstado {
  return ESTADOS_DOCUMENTO[estado] ?? { texto: estado, tono: "neutro" };
}

export function estadoCicloVisual(publicado: boolean): EtiquetaEstado {
  return publicado
    ? { texto: "Publicada", tono: "exito" }
    : { texto: "Borrador", tono: "neutro" };
}

export function tonoFranjaPostulacion(estado: EstadoPostulacion): TonoFranja {
  if (estado === "Otorgada") {
    return "logrado";
  }
  if (estado === "EnVerificacion" || estado === "EnEvaluacion") {
    return "proceso";
  }
  return "inicio";
}

export function etiquetaTipoCriterio(tipo: TipoCriterioElegibilidad): string {
  return ETIQUETAS_TIPO_CRITERIO[tipo] ?? tipo;
}

export function etiquetaOperadorCriterio(operador: OperadorCriterio): string {
  return ETIQUETAS_OPERADOR[operador] ?? operador;
}

export function resumirCriterio(criterio: CriterioElegibilidadDto): string {
  const tipo = etiquetaTipoCriterio(criterio.tipo);
  const operador = etiquetaOperadorCriterio(criterio.operador);
  return `${tipo} ${operador} ${criterio.valor ?? "—"}`;
}

export function etiquetaMotivoRetiro(motivo: MotivoRetiro | null | undefined): string {
  if (!motivo) {
    return "—";
  }
  return ETIQUETAS_MOTIVO_RETIRO[motivo] ?? motivo;
}

export function etiquetaCondicionMatricula(condicion: CondicionMatricula | null | undefined): string {
  if (!condicion) {
    return "Sin indicar";
  }
  return condicion === "Matriculado" ? "Matriculado" : "Admitido";
}

/**
 * Formatea una fecha límite sin hora (`DateOnly` `AAAA-MM-DD`) explicitando la regla R20:
 * el día límite está incluido hasta las 23:59 UTC-4.
 */
export function formatearFechaLimiteUtc4(fechaIso: string): string {
  return `${formatearFechaCorta(fechaIso)}, hasta las 23:59 UTC-4`;
}

/** Formatea un rango de ventana de convocatoria en UTC-4 (R20). */
export function formatearVentanaUtc4(fechaApertura: string, fechaCierre: string): string {
  return `${formatearFechaCorta(fechaApertura)} — ${formatearFechaCorta(fechaCierre)} (23:59 UTC-4)`;
}

/** Formatea una fecha/hora UTC de registro o retiro en la zona horaria de negocio UTC-4. */
export function formatearMarcaTiempoUtc4(isoUtc: string | null | undefined): string {
  if (!isoUtc) {
    return "—";
  }
  return `${formatearFechaHora(isoUtc)} UTC-4`;
}

/**
 * Determina si una fecha límite (`DateOnly` `AAAA-MM-DD`) ya venció según el reloj de negocio UTC-4 (R20: inclusive
 * hasta las 23:59:59 UTC-4). Permite inyectar `fechaHoyUtc4Iso` (`AAAA-MM-DD`) para pruebas determinísticas.
 */
export function fechaLimiteVencidaUtc4(fechaLimiteIso: string | null | undefined, fechaHoyUtc4Iso: string): boolean {
  if (!fechaLimiteIso) {
    return false;
  }
  return fechaHoyUtc4Iso > fechaLimiteIso;
}

/** Fecha actual (`AAAA-MM-DD`) en zona horaria de negocio UTC-4 (`America/Caracas`). */
export function hoyIsoUtc4(ahora: Date = new Date()): string {
  const partes = new Intl.DateTimeFormat("en-CA", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    timeZone: "America/Caracas",
  }).formatToParts(ahora);
  const anio = partes.find((p) => p.type === "year")?.value ?? "";
  const mes = partes.find((p) => p.type === "month")?.value ?? "";
  const dia = partes.find((p) => p.type === "day")?.value ?? "";
  return `${anio}-${mes}-${dia}`;
}

export function esPerfilCompletandoRegistro(perfil: PerfilPostulanteDto | null | undefined): boolean {
  return perfil?.estadoRegistro === "COMPLETANDO_REGISTRO";
}

export function puedeEditarOPublicarCiclo(ciclo: CicloPostulacionDto): boolean {
  return !ciclo.publicado;
}

export function puedePostularEnVentana(ventana: VentanaCicloDto | null | undefined): boolean {
  return Boolean(ventana?.admitePostulaciones);
}

export function puedeRetirarPostulacion(estado: EstadoPostulacion): boolean {
  return estado === "Recibida" || estado === "EnVerificacion";
}

export function puedeCargarDocumento(estadoPostulacion: EstadoPostulacion, documento: DocumentoCargadoDto): boolean {
  if (estadoPostulacion !== "Recibida") {
    return false;
  }
  return documento.estado === "Faltante" || documento.estado === "Rechazado";
}

export function puedeRechazarDocumento(estadoPostulacion: EstadoPostulacion, documento: DocumentoCargadoDto): boolean {
  if (estadoPostulacion !== "Recibida") {
    return false;
  }
  return documento.estado === "Cargado" || documento.estado === "Validado";
}

export function puedeVerificarElegibilidad(estado: EstadoPostulacion): boolean {
  return estado === "EnVerificacion";
}

export function puedeAnularNoElegible(estado: EstadoPostulacion): boolean {
  return estado === "NoElegible";
}

/** Identificador corto legible para la bandeja del coordinador (D7, mientras S3 no incluya nombre/cédula). */
export function identificadorCortoPostulante(postulanteId: string): string {
  const limpio = postulanteId.trim();
  if (limpio.length <= 8) {
    return limpio || "—";
  }
  return `POST-${limpio.slice(0, 8).toUpperCase()}`;
}

export interface EntradaValidacionCiclo {
  programaId?: string;
  codigoPeriodo?: string;
  fechaApertura: string;
  fechaCierre: string;
  cupoNuevos: number | string | null | undefined;
  criterios: CriterioElegibilidadDto[];
  documentos: DocumentoRequeridoDto[];
  esEdicion?: boolean;
}

/**
 * Valida en cliente el formulario de ciclo reproduciendo los mensajes exactos de HU-02.1.
 * Devuelve `null` si todo es válido o el mensaje exacto de error.
 */
export function validarFormularioCiclo(entrada: EntradaValidacionCiclo): string | null {
  if (!entrada.esEdicion) {
    if (!entrada.programaId?.trim()) {
      return "Selecciona el programa para este ciclo.";
    }
    if (!entrada.codigoPeriodo?.trim()) {
      return "Selecciona el periodo académico del ciclo.";
    }
  }
  if (!entrada.fechaApertura || !entrada.fechaCierre) {
    return "Indica las fechas de apertura y cierre del ciclo.";
  }
  if (entrada.fechaCierre <= entrada.fechaApertura) {
    return "La fecha de cierre debe ser posterior a la fecha de apertura.";
  }
  const cupo = typeof entrada.cupoNuevos === "string" ? Number(entrada.cupoNuevos) : entrada.cupoNuevos;
  if (cupo === null || cupo === undefined || Number.isNaN(cupo) || !Number.isInteger(cupo) || cupo <= 0) {
    return "Indica el cupo disponible del ciclo.";
  }
  for (const criterio of entrada.criterios) {
    if (!criterio.valor?.trim()) {
      return `Indica el valor de '${etiquetaTipoCriterio(criterio.tipo)}'.`;
    }
  }
  for (const doc of entrada.documentos) {
    if (!doc.nombre?.trim()) {
      return "Indica el nombre del documento.";
    }
  }
  return null;
}

/** Valida motivo y fecha límite de rechazo de documento (HU-03.2). */
export function validarRechazoDocumento(motivo: string, fechaLimiteResubida: string): string | null {
  if (!motivo.trim()) {
    return "Indica el motivo del rechazo.";
  }
  if (!fechaLimiteResubida.trim()) {
    return "Indica la fecha límite para volver a subir el documento.";
  }
  return null;
}

/** Valida justificación obligatoria para anular un resultado NoElegible (HU-04.2). */
export function validarAnulacionNoElegible(justificacion: string): string | null {
  if (!justificacion.trim()) {
    return "Indica la justificación para anular este resultado.";
  }
  return null;
}

/** Convierte bytes a Base64 estándar sin prefijo data-URL. */
export function bytesABase64(bytes: Uint8Array): string {
  let binario = "";
  const bloque = 0x8000;
  for (let i = 0; i < bytes.length; i += bloque) {
    const sub = bytes.subarray(i, i + bloque);
    binario += String.fromCharCode(...sub);
  }
  return btoa(binario);
}

/** Lee un `File` del navegador y construye `CargarDocumentoRequest` en JSON Base64 (D3). */
export async function archivoACargarDocumentoRequest(archivo: File): Promise<CargarDocumentoRequest> {
  const buffer = await archivo.arrayBuffer();
  const bytes = new Uint8Array(buffer);
  if (bytes.length === 0) {
    throw new Error("El archivo seleccionado está vacío.");
  }
  return {
    nombreArchivoOriginal: archivo.name,
    tipoMime: archivo.type || "application/octet-stream",
    contenidoBase64: bytesABase64(bytes),
  };
}
