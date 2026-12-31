import type { TonoEstado } from "@/components/ui/Estado";
import type {
  CanalNotificacionTipo,
  CicloResumenNotificacionDto,
  EstadoEnvioNotificacion,
  RegistroEnvioDto,
} from "@/lib/contratos/s6-comunicaciones";

export const MENSAJE_CORREO_MINIMO =
  "El correo electrónico es el canal mínimo y no se puede desactivar.";

export const MENSAJE_DIAS_ANTICIPACION_INVALIDO =
  "Indica cuántos días antes del vencimiento se envía el recordatorio.";

export const MENSAJE_SIN_PERMISO_PROGRAMA =
  "No tienes permiso para gestionar este programa.";

export const CANALES_ADICIONALES_DISPONIBLES: ReadonlyArray<{
  valor: CanalNotificacionTipo;
  etiqueta: string;
  descripcion: string;
}> = [
  {
    valor: "Sms",
    etiqueta: "SMS",
    descripcion: "Envía avisos adicionales por mensaje de texto junto con el correo electrónico.",
  },
];

export const HITOS_ENVIO_MASIVO: ReadonlyArray<{ valor: string; etiqueta: string }> = [
  { valor: "RESULTADO_EVALUACION_CICLO", etiqueta: "Resultado de evaluación del ciclo" },
  { valor: "CONVOCATORIA_PUBLICADA", etiqueta: "Convocatoria publicada" },
  { valor: "AVISO_GENERAL_CICLO", etiqueta: "Aviso general del ciclo" },
];

export function normalizarCanalNotificacion(
  valor: CanalNotificacionTipo | string | number
): CanalNotificacionTipo {
  if (valor === 2 || String(valor).trim().toUpperCase() === "SMS") {
    return "Sms";
  }
  return "Correo";
}

export function normalizarEstadoEnvio(
  valor: EstadoEnvioNotificacion | string | number
): EstadoEnvioNotificacion {
  if (valor === 2 || String(valor).trim().toUpperCase() === "ENTREGADO") {
    return "ENTREGADO";
  }
  if (valor === 3 || String(valor).trim().toUpperCase() === "FALLIDO") {
    return "FALLIDO";
  }
  return "PENDIENTE";
}

export function etiquetaCanal(canal: CanalNotificacionTipo | string | number): string {
  return normalizarCanalNotificacion(canal) === "Sms" ? "SMS" : "Correo electrónico";
}

export function presentacionEstadoEnvio(estado: EstadoEnvioNotificacion | string | number): {
  etiqueta: string;
  tono: TonoEstado;
  codigo: EstadoEnvioNotificacion;
} {
  const codigo = normalizarEstadoEnvio(estado);
  if (codigo === "ENTREGADO") {
    return { etiqueta: "Entregado", tono: "exito", codigo };
  }
  if (codigo === "FALLIDO") {
    return { etiqueta: "Fallido", tono: "peligro", codigo };
  }
  return { etiqueta: "Pendiente", tono: "alerta", codigo };
}

export interface ResultadoValidacionCanales {
  valido: boolean;
  error: string | null;
  canalesAdicionales: CanalNotificacionTipo[];
}

export function validarActualizacionCanales(
  incluirCorreo: boolean,
  canalesAdicionales: ReadonlyArray<CanalNotificacionTipo | string>
): ResultadoValidacionCanales {
  if (!incluirCorreo) {
    return {
      valido: false,
      error: MENSAJE_CORREO_MINIMO,
      canalesAdicionales: [],
    };
  }

  const unicos = Array.from(
    new Set(
      canalesAdicionales
        .map((canal) => normalizarCanalNotificacion(canal))
        .filter((canal) => canal !== "Correo")
    )
  );

  return {
    valido: true,
    error: null,
    canalesAdicionales: unicos,
  };
}

export interface ResultadoValidacionDias {
  valido: boolean;
  error: string | null;
  dias: number[];
}

/**
 * Parsea y valida días enteros mayores que cero (HU-30.1 Escenarios 1, 2, 3 y 7).
 * Acepta una lista separada por comas o espacios (por ejemplo "7, 2" o "10").
 */
export function parsearYValidarDiasAnticipacion(entrada: string): ResultadoValidacionDias {
  const limpio = entrada.trim();
  if (!limpio) {
    return { valido: true, error: null, dias: [] };
  }

  const tokens = limpio
    .split(/[\s,;]+/)
    .map((parte) => parte.trim())
    .filter(Boolean);

  const dias: number[] = [];
  for (const token of tokens) {
    if (!/^-?\d+$/.test(token)) {
      return { valido: false, error: MENSAJE_DIAS_ANTICIPACION_INVALIDO, dias: [] };
    }
    const numero = Number(token);
    if (!Number.isInteger(numero) || numero <= 0) {
      return { valido: false, error: MENSAJE_DIAS_ANTICIPACION_INVALIDO, dias: [] };
    }
    dias.push(numero);
  }

  const ordenados = Array.from(new Set(dias)).sort((a, b) => b - a);
  return { valido: true, error: null, dias: ordenados };
}

export interface ResumenLoteEnvios {
  loteId: string;
  total: number;
  pendientes: number;
  entregados: number;
  fallidos: number;
}

export function resumirLotesConFallidos(registros: readonly RegistroEnvioDto[]): ResumenLoteEnvios[] {
  const porLote = new Map<string, ResumenLoteEnvios>();

  for (const registro of registros) {
    if (!registro.loteId) {
      continue;
    }
    const actual = porLote.get(registro.loteId) ?? {
      loteId: registro.loteId,
      total: 0,
      pendientes: 0,
      entregados: 0,
      fallidos: 0,
    };
    actual.total += 1;
    const estado = normalizarEstadoEnvio(registro.estado);
    if (estado === "ENTREGADO") {
      actual.entregados += 1;
    } else if (estado === "FALLIDO") {
      actual.fallidos += 1;
    } else {
      actual.pendientes += 1;
    }
    porLote.set(registro.loteId, actual);
  }

  return Array.from(porLote.values()).filter((lote) => lote.fallidos > 0);
}

export interface CicloNormalizadoNotificacion extends CicloResumenNotificacionDto {
  nombre: string;
}

/**
 * Normaliza la respuesta de `GET /api/v1/ciclos` de S3, soportando tanto `ListaCiclosDto`
 * (`{ ciclos: [...] }`) como un arreglo directo `[]`, garantizando siempre un `nombre` legible
 * no vacío incluso cuando `CicloPostulacionDto` no expone el campo `nombre`.
 */
export function normalizarCiclosNotificacion(
  datos: unknown,
  mapaProgramas: Readonly<Record<string, string>> = {}
): CicloNormalizadoNotificacion[] {
  const crudos: unknown[] = Array.isArray(datos)
    ? datos
    : datos && typeof datos === "object" && "ciclos" in datos && Array.isArray((datos as { ciclos?: unknown }).ciclos)
      ? ((datos as { ciclos: unknown[] }).ciclos)
      : [];

  const resultado: CicloNormalizadoNotificacion[] = [];
  for (const item of crudos) {
    if (!item || typeof item !== "object") {
      continue;
    }
    const c = item as Partial<CicloResumenNotificacionDto>;
    const id = typeof c.id === "string" ? c.id.trim() : "";
    const programaId = typeof c.programaId === "string" ? c.programaId.trim() : "";
    if (!id || !programaId) {
      continue;
    }

    const nombreCrudo = typeof c.nombre === "string" ? c.nombre.trim() : "";
    const codigoPeriodo = typeof c.codigoPeriodo === "string" ? c.codigoPeriodo.trim() : "";
    const nombrePrograma = mapaProgramas[programaId]?.trim() ?? "";

    const nombre =
      nombreCrudo ||
      (nombrePrograma && codigoPeriodo ? `${nombrePrograma} · ${codigoPeriodo}` : "") ||
      codigoPeriodo ||
      `Ciclo ${id.slice(0, 8)}`;

    resultado.push({
      id,
      programaId,
      nombre,
      codigoPeriodo: codigoPeriodo || null,
      estado: typeof c.estado === "string" ? c.estado : null,
    });
  }

  return resultado;
}

export function etiquetaCicloNotificacion(ciclo: CicloResumenNotificacionDto): string {
  const nombre = ciclo.nombre?.trim() ?? "";
  const periodo = ciclo.codigoPeriodo?.trim() ?? "";
  if (nombre) {
    if (periodo && !nombre.includes(periodo)) {
      return `${nombre} (${periodo})`;
    }
    return nombre;
  }
  if (periodo) {
    return periodo;
  }
  return `Ciclo ${ciclo.id.slice(0, 8)}`;
}

export function formatearFechaHoraUtc4(isoUtc: string | null | undefined): string {
  if (!isoUtc) {
    return "Sin registro";
  }
  const fecha = new Date(isoUtc);
  if (Number.isNaN(fecha.getTime())) {
    return isoUtc;
  }
  return new Intl.DateTimeFormat("es-VE", {
    timeZone: "America/Caracas",
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hour12: false,
  }).format(fecha);
}
