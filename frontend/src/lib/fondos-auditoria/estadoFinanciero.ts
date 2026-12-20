import { formatearMoneda } from "@/lib/formato";
import type {
  EstadoFinancieroDto,
  FormatoExportacion,
  SolicitarExportacionFinancieraRequest,
} from "@/lib/contratos/s6-fondos-auditoria";

/**
 * Presentación del estado financiero de un programa (RF-23 · HU-23.1), separada del componente para probarla sin
 * navegador. Las cifras las calcula S6 (`CalculadoraEstadoFinanciero`); aquí no se suma, resta ni redondea nada.
 */

export const MENSAJE_SIN_PROGRAMA = "Elige un programa para ver su estado financiero.";
export const NOTA_SIN_MOVIMIENTOS = "Sin movimientos registrados en el programa.";
export const MENSAJE_ERROR_CONSULTA = "No se pudo consultar el estado financiero del programa.";

export function rutaEstadoFinanciero(programaId: string): string {
  return `/api/v1/reportes/financiero/programas/${encodeURIComponent(programaId)}`;
}

export function rutaExportacionesFinancieras(programaId: string): string {
  return `${rutaEstadoFinanciero(programaId)}/exportaciones`;
}

export interface TerminoEcuacion {
  id: "total" | "comprometido" | "desembolsado" | "disponible";
  etiqueta: string;
  valor: string;
  /** «Disponible», el resultado, va en el tamaño mayor (Figma 08). */
  resultado: boolean;
}

/** «Presupuesto total − Comprometido − Desembolsado = Disponible», con los cuatro valores de S6 tal cual. */
export function terminosEcuacion(estado: EstadoFinancieroDto): TerminoEcuacion[] {
  const m = (monto: number) => formatearMoneda(monto, estado.moneda);
  return [
    { id: "total", etiqueta: "Presupuesto total", valor: m(estado.presupuestoTotal), resultado: false },
    { id: "comprometido", etiqueta: "Comprometido", valor: m(estado.comprometido), resultado: false },
    { id: "desembolsado", etiqueta: "Desembolsado", valor: m(estado.desembolsado), resultado: false },
    { id: "disponible", etiqueta: "Disponible", valor: m(estado.disponible), resultado: true },
  ];
}

export interface FilaCifra {
  id: string;
  etiqueta: string;
  valor: string;
}

function cantidad(n: number, singular: string, plural: string): string {
  return `${n.toLocaleString("es-VE")} ${n === 1 ? singular : plural}`;
}

/** Desglose de lo comprometido: becas, ofertas pendientes y renovaciones pendientes (HU-23.1 Escenario 1). */
export function filasComprometido(estado: EstadoFinancieroDto): FilaCifra[] {
  const m = (monto: number) => formatearMoneda(monto, estado.moneda);
  const d = estado.desgloseBecas;
  return [
    { id: "becas", etiqueta: "Becas otorgadas sin desembolsar", valor: m(estado.comprometidoBecas) },
    {
      id: "ofertas",
      etiqueta: "Ofertas pendientes",
      valor: `${m(estado.comprometidoOfertasPendientes)} · ${cantidad(d.ofertasPendientesCantidad, "oferta", "ofertas")}`,
    },
    {
      id: "renovaciones",
      etiqueta: "Renovaciones pendientes",
      valor: `${m(estado.comprometidoRenovacionesPendientes)} · ${cantidad(d.renovacionesPendientesCantidad, "renovación", "renovaciones")}`,
    },
  ];
}

/** Conteo de becas por estado (HU-23.1 Escenario 1). */
export function filasBecasPorEstado(estado: EstadoFinancieroDto): FilaCifra[] {
  const d = estado.desgloseBecas;
  return [
    { id: "activas", etiqueta: "Activas", valor: d.activas.toLocaleString("es-VE") },
    { id: "suspendidas", etiqueta: "Suspendidas", valor: d.suspendidas.toLocaleString("es-VE") },
    { id: "inactivas", etiqueta: "Inactivas", valor: d.inactivas.toLocaleString("es-VE") },
    { id: "revocadas", etiqueta: "Revocadas", valor: d.revocadas.toLocaleString("es-VE") },
  ];
}

/**
 * Cuerpo del `POST` de exportación: siempre con el `snapshotId` de las cifras en pantalla (Anexo A HU-23.1,
 * Escenario 5). Sin cifras consultadas no hay exportación (`null`): nunca se pide sin instantánea, porque S6
 * recalcularía con movimientos posteriores.
 */
export function construirSolicitudExportacion(
  estado: EstadoFinancieroDto | null,
  formato: FormatoExportacion
): (SolicitarExportacionFinancieraRequest & { snapshotId: string }) | null {
  if (!estado?.snapshotId) {
    return null;
  }
  return { snapshotId: estado.snapshotId, formato };
}

export type ResultadoEstadoFinanciero =
  | { tipo: "sinPrograma" }
  | { tipo: "cifras"; estado: EstadoFinancieroDto }
  | { tipo: "accesoDenegado"; mensaje: string }
  | { tipo: "error"; mensaje: string };

/**
 * Lo que muestra la vista según la consulta a S6: el `403` es acceso denegado sin cifras ni «Exportar»
 * (HU-23.1 FA-4); cualquier otro error muestra el detalle de S6 tal cual.
 */
export function interpretarConsulta(
  programaId: string | null,
  respuesta: { ok: true; datos: EstadoFinancieroDto } | { ok: false; status: number; mensaje: string } | null
): ResultadoEstadoFinanciero {
  if (!programaId || !respuesta) {
    return { tipo: "sinPrograma" };
  }
  if (respuesta.ok) {
    return { tipo: "cifras", estado: respuesta.datos };
  }
  return respuesta.status === 403
    ? { tipo: "accesoDenegado", mensaje: respuesta.mensaje }
    : { tipo: "error", mensaje: respuesta.mensaje };
}

/** «Exportar» solo existe cuando hay cifras consultadas en pantalla. */
export function puedeExportar(resultado: ResultadoEstadoFinanciero): boolean {
  return resultado.tipo === "cifras";
}
