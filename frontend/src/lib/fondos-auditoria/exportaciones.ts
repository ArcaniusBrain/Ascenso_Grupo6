import { ErrorApiAscenso } from "@/lib/bff/client";
import type {
  EstadoExportacion,
  ExportacionAuditoriaDto,
  ExportacionFinancieraDto,
  FormatoExportacion,
  TipoExportacionAuditoria,
} from "@/lib/contratos/s6-fondos-auditoria";

/**
 * Seguimiento común de las exportaciones del estado financiero (RF-23 · HU-23.1) y de auditoría (RF-36 · HU-36.1)
 * (`mostrar-estado-financiero-auditoria`, design D5): normaliza los dos DTO de S6, espera sin bloquear la plataforma
 * y recuerda en la sesión de la pestaña qué exportaciones pidió la persona, para retomarlas al volver a la sección.
 */

export type FamiliaExportacion = "financiero" | "auditoria";

export const OPCIONES_FORMATO: { valor: FormatoExportacion; etiqueta: string }[] = [
  { valor: "CSV", etiqueta: "CSV (hoja de cálculo)" },
  { valor: "JSON", etiqueta: "JSON" },
];

/** Mensajes de S6 para cuando el DTO no trae el suyo (RF-23 `mensaje` es opcional). */
const MENSAJES_POR_DEFECTO: Record<FamiliaExportacion, Record<EstadoExportacion, string>> = {
  financiero: {
    PREPARANDO: "La exportación del estado financiero está en curso.",
    LISTO: "La exportación del estado financiero está lista para descarga.",
    FALLIDO: "No se pudo generar el archivo de exportación. Intenta nuevamente.",
  },
  auditoria: {
    PREPARANDO: "La exportación se está generando.",
    LISTO: "La exportación de auditoría está lista para descarga.",
    FALLIDO: "No se pudo generar la exportación. Intenta de nuevo.",
  },
};

export interface EstadoExportacionVista {
  id: string;
  familia: FamiliaExportacion;
  estado: EstadoExportacion;
  /** Mensaje de S6 tal cual. */
  mensaje: string;
  /** Ruta del archivo; solo cuando está `LISTO` (sin archivo no hay «Descargar»). */
  rutaArchivo: string | null;
  nombreArchivo: string | null;
  programaId: string | null;
  tipo: TipoExportacionAuditoria | null;
  formato: FormatoExportacion;
  solicitadoEnUtc: string;
}

export function normalizarExportacion(dto: ExportacionFinancieraDto, familia: "financiero"): EstadoExportacionVista;
export function normalizarExportacion(dto: ExportacionAuditoriaDto, familia: "auditoria"): EstadoExportacionVista;
export function normalizarExportacion(
  dto: ExportacionFinancieraDto | ExportacionAuditoriaDto,
  familia: FamiliaExportacion
): EstadoExportacionVista {
  const esAuditoria = familia === "auditoria";
  const auditoria = dto as ExportacionAuditoriaDto;
  const financiero = dto as ExportacionFinancieraDto;
  const mensaje = (esAuditoria ? auditoria.mensajeEstado : financiero.mensaje) || MENSAJES_POR_DEFECTO[familia][dto.estado];
  const ruta = esAuditoria ? auditoria.enlaceDescarga : financiero.rutaDescarga;

  return {
    id: dto.exportacionId,
    familia,
    estado: dto.estado,
    mensaje,
    rutaArchivo: dto.estado === "LISTO" ? (ruta ?? null) : null,
    nombreArchivo: dto.nombreArchivo ?? null,
    programaId: dto.programaId ?? null,
    tipo: esAuditoria ? auditoria.tipo : null,
    formato: dto.formato,
    solicitadoEnUtc: dto.solicitadoEnUtc,
  };
}

/** Ruta de consulta de una exportación según su familia. */
export function rutaConsultaExportacion(familia: FamiliaExportacion, exportacionId: string): string {
  const id = encodeURIComponent(exportacionId);
  return familia === "financiero"
    ? `/api/v1/reportes/financiero/exportaciones/${id}`
    : `/api/v1/reportes/auditoria/exportaciones/${id}`;
}

export interface ErrorExportacion {
  accesoDenegado: boolean;
  mensaje: string;
  codigo: string | null;
}

/** El `403` es acceso denegado (sin cifras ni archivo); el resto muestra el detalle de S6 tal cual. */
export function interpretarError(error: unknown, mensajeGenerico: string): ErrorExportacion {
  if (error instanceof ErrorApiAscenso) {
    return { accesoDenegado: error.status === 403, mensaje: error.message, codigo: error.code };
  }
  return { accesoDenegado: false, mensaje: mensajeGenerico, codigo: null };
}

// ── Espera no bloqueante ──

export interface OpcionesEsperaExportacion {
  consultar: () => Promise<EstadoExportacionVista>;
  alActualizar?: (vista: EstadoExportacionVista) => void;
  intervaloMs?: number;
  intentosMaximos?: number;
  senal?: AbortSignal;
  dormir?: (ms: number, senal?: AbortSignal) => Promise<void>;
}

function dormirCancelable(ms: number, senal?: AbortSignal): Promise<void> {
  return new Promise((resolver) => {
    if (senal?.aborted) {
      resolver();
      return;
    }
    const temporizador = setTimeout(resolver, ms);
    senal?.addEventListener(
      "abort",
      () => {
        clearTimeout(temporizador);
        resolver();
      },
      { once: true }
    );
  });
}

/**
 * Consulta la exportación hasta que deja de estar `PREPARANDO` (HU-23.1 FA-3, HU-36.1 FA-5). Intervalo de 1 s y tope de
 * 120 intentos, como RF-34 (Anexo B HU-23.1 #1 sin umbral). Se detiene al cancelar la señal, sin dejar temporizadores.
 */
export async function esperarExportacion({
  consultar,
  alActualizar,
  intervaloMs = 1000,
  intentosMaximos = 120,
  senal,
  dormir = dormirCancelable,
}: OpcionesEsperaExportacion): Promise<EstadoExportacionVista | null> {
  let ultima: EstadoExportacionVista | null = null;

  for (let intento = 0; intento < intentosMaximos; intento++) {
    if (senal?.aborted) {
      return ultima;
    }

    ultima = await consultar();
    if (senal?.aborted) {
      return ultima;
    }

    alActualizar?.(ultima);
    if (ultima.estado !== "PREPARANDO") {
      return ultima;
    }

    await dormir(intervaloMs, senal);
  }

  return ultima;
}

// ── Registro de la sesión (sessionStorage) ──

/** Clave del registro en `sessionStorage`: solo identificadores opacos, nunca tokens ni cifras (ADR-28). */
export const CLAVE_REGISTRO_EXPORTACIONES = "ascenso.exportaciones.v1";

export interface EntradaRegistroExportacion {
  familia: FamiliaExportacion;
  exportacionId: string;
  usuarioId: string;
  programaId: string | null;
  tipo: TipoExportacionAuditoria | null;
  formato: FormatoExportacion;
  solicitadoEnUtc: string;
}

/** Lo que se usa de `Storage`; inyectable para probarlo sin navegador. */
export interface AlmacenSesion {
  getItem(clave: string): string | null;
  setItem(clave: string, valor: string): void;
}

function esEntradaValida(valor: unknown): valor is EntradaRegistroExportacion {
  if (!valor || typeof valor !== "object") {
    return false;
  }
  const e = valor as Partial<EntradaRegistroExportacion>;
  return (
    (e.familia === "financiero" || e.familia === "auditoria") &&
    typeof e.exportacionId === "string" &&
    typeof e.usuarioId === "string" &&
    typeof e.solicitadoEnUtc === "string"
  );
}

function leerTodo(almacen: AlmacenSesion): EntradaRegistroExportacion[] {
  try {
    const crudo = almacen.getItem(CLAVE_REGISTRO_EXPORTACIONES);
    const lista: unknown = crudo ? JSON.parse(crudo) : [];
    return Array.isArray(lista) ? lista.filter(esEntradaValida) : [];
  } catch {
    return [];
  }
}

function escribir(almacen: AlmacenSesion, lista: EntradaRegistroExportacion[]): void {
  try {
    almacen.setItem(CLAVE_REGISTRO_EXPORTACIONES, JSON.stringify(lista));
  } catch {
    // Almacenamiento no disponible o lleno: la exportación sigue en pantalla, solo no se retoma al volver.
  }
}

/** Exportaciones de la persona en esta pestaña, de la más reciente a la más antigua; se descartan las de otro usuario. */
export function leerRegistro(
  almacen: AlmacenSesion,
  usuarioId: string,
  familia?: FamiliaExportacion
): EntradaRegistroExportacion[] {
  return leerTodo(almacen)
    .filter((e) => e.usuarioId === usuarioId && (!familia || e.familia === familia))
    .sort((a, b) => b.solicitadoEnUtc.localeCompare(a.solicitadoEnUtc));
}

/** Agrega (o reemplaza) una exportación y borra de paso las de otro usuario que usó la misma pestaña. */
export function agregarAlRegistro(almacen: AlmacenSesion, entrada: EntradaRegistroExportacion): void {
  const propias = leerTodo(almacen).filter(
    (e) => e.usuarioId === entrada.usuarioId && e.exportacionId !== entrada.exportacionId
  );
  escribir(almacen, [entrada, ...propias]);
}

export function entradaDesdeVista(vista: EstadoExportacionVista, usuarioId: string): EntradaRegistroExportacion {
  return {
    familia: vista.familia,
    exportacionId: vista.id,
    usuarioId,
    programaId: vista.programaId,
    tipo: vista.tipo,
    formato: vista.formato,
    solicitadoEnUtc: vista.solicitadoEnUtc,
  };
}

// ── Filas de la lista de la sesión ──

export interface FilaExportacion {
  entrada: EntradaRegistroExportacion;
  /** Último estado conocido; `null` mientras se consulta por primera vez. */
  vista: EstadoExportacionVista | null;
  /** Mensaje del sistema tal cual si la consulta falló (por ejemplo, `404` o `403`). */
  error: string | null;
}

/** Inserta o actualiza la fila de una exportación, manteniendo la más reciente primero. */
export function fusionarFila(filas: readonly FilaExportacion[], fila: FilaExportacion): FilaExportacion[] {
  const resto = filas.filter((f) => f.entrada.exportacionId !== fila.entrada.exportacionId);
  return [fila, ...resto].sort((a, b) => b.entrada.solicitadoEnUtc.localeCompare(a.entrada.solicitadoEnUtc));
}

export function tonoEstadoExportacion(estado: EstadoExportacion): "info" | "exito" | "peligro" {
  return estado === "LISTO" ? "exito" : estado === "FALLIDO" ? "peligro" : "info";
}

export function etiquetaEstadoExportacion(estado: EstadoExportacion): string {
  return estado === "LISTO" ? "Lista" : estado === "FALLIDO" ? "Fallida" : "En curso";
}

export type ResultadoSolicitud =
  | { ok: true; vista: EstadoExportacionVista; filas: FilaExportacion[] }
  | { ok: false; error: ErrorExportacion; filas: FilaExportacion[] };

/**
 * Pide una exportación a S6. Si S6 la acepta, queda en el registro de la sesión y encabeza la lista; si la rechaza
 * (`403`, `404`, `422`, `503`), se devuelve su mensaje tal cual y la lista no cambia: no hay archivo que ofrecer.
 */
export async function solicitarExportacion({
  solicitar,
  usuarioId,
  almacen,
  filas,
  mensajeGenerico,
}: {
  solicitar: () => Promise<EstadoExportacionVista>;
  usuarioId: string;
  almacen: AlmacenSesion | null;
  filas: readonly FilaExportacion[];
  mensajeGenerico: string;
}): Promise<ResultadoSolicitud> {
  try {
    const vista = await solicitar();
    const entrada = entradaDesdeVista(vista, usuarioId);
    if (almacen) {
      agregarAlRegistro(almacen, entrada);
    }
    return { ok: true, vista, filas: fusionarFila(filas, { entrada, vista, error: null }) };
  } catch (err) {
    return { ok: false, error: interpretarError(err, mensajeGenerico), filas: [...filas] };
  }
}
