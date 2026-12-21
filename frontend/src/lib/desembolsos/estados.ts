import type { TonoEstado } from "@/components/ui/Estado";
import type { EstadoPeldano } from "@/lib/ui/escalera";
import type {
  DesembolsoBandejaDto,
  DesembolsoCalendarioDto,
  DestinatarioDesembolso,
  EstadoDesembolso,
  PagoDesembolsoDto,
  PagoPendienteBandejaDto,
  TipoIncidencia,
} from "@/lib/contratos/s4-desembolsos";

/**
 * Un desembolso tal como lo muestran la bandeja de Finanzas y la sección de la beca. Reúne la fila de la bandeja y la
 * del calendario (mostrar-desembolsos-pagos D1): el pago pendiente de confirmar y el tipo de incidencia ya resueltos.
 */
export interface DesembolsoVista {
  id: string;
  becaId: string;
  becarioNombre: string;
  programaNombre: string | null;
  codigoPeriodo: string;
  fechaPrevista: string;
  monto: number;
  moneda: string;
  destinatario: DestinatarioDesembolso;
  destinatarioNombre: string;
  estado: EstadoDesembolso;
  tipoIncidencia: TipoIncidencia | null;
  pagoPendiente: PagoPendienteBandejaDto | null;
  pagos: PagoDesembolsoDto[];
}

export function desdeBandeja(fila: DesembolsoBandejaDto): DesembolsoVista {
  return {
    id: fila.desembolsoId,
    becaId: fila.becaId,
    becarioNombre: fila.becarioNombre,
    programaNombre: fila.programaNombre,
    codigoPeriodo: fila.codigoPeriodo,
    fechaPrevista: fila.fechaPrevista,
    monto: fila.monto,
    moneda: fila.moneda,
    destinatario: fila.destinatario,
    destinatarioNombre: fila.destinatarioNombre,
    estado: fila.estado,
    tipoIncidencia: fila.tipoIncidencia,
    pagoPendiente: fila.pagoPendiente,
    pagos: [],
  };
}

export function desdeCalendario(
  d: DesembolsoCalendarioDto,
  becaId: string,
  becarioNombre: string,
  programaNombre: string | null = null
): DesembolsoVista {
  const pagos = d.pagos ?? [];
  const pendiente = pagos.find((p) => p.estado === "Registrado") ?? null;
  const conIncidencia = [...pagos].reverse().find((p) => p.tipoIncidencia !== null) ?? null;
  return {
    id: d.id,
    becaId,
    becarioNombre,
    programaNombre,
    codigoPeriodo: d.codigoPeriodo,
    fechaPrevista: d.fechaPrevista,
    monto: d.monto,
    moneda: d.moneda,
    destinatario: d.destinatario,
    destinatarioNombre: d.destinatarioNombre,
    estado: d.estado,
    tipoIncidencia: d.estado === "ConIncidencia" ? (conIncidencia?.tipoIncidencia ?? null) : null,
    pagoPendiente: pendiente
      ? { pagoId: pendiente.id, fecha: pendiente.fecha, monto: pendiente.monto, moneda: pendiente.moneda, metodo: pendiente.metodo }
      : null,
    pagos,
  };
}

/**
 * Etiqueta y tono del estado. Un desembolso marcado como fallido o devuelto se ve como NO pagado (HU-20.2 Escenario 1),
 * y el pago registrado que falta confirmar se distingue del programado (HU-20.1 paso 4).
 */
export function presentacionEstado(d: Pick<DesembolsoVista, "estado" | "tipoIncidencia" | "pagoPendiente">): {
  texto: string;
  tono: TonoEstado;
} {
  switch (d.estado) {
    case "Programado":
      return d.pagoPendiente ? { texto: "Pago por confirmar", tono: "acento" } : { texto: "Programado", tono: "info" };
    case "Aplazado":
      return { texto: "Aplazado", tono: "neutro" };
    case "Pagado":
      return { texto: "Pagado", tono: "exito" };
    case "ConIncidencia":
      if (d.tipoIncidencia === "Fallido") {
        return { texto: "Fallido, no pagado", tono: "peligro" };
      }
      if (d.tipoIncidencia === "Devuelto") {
        return { texto: "Devuelto, no pagado", tono: "peligro" };
      }
      return { texto: "Con incidencia, no pagado", tono: "peligro" };
    case "Cancelado":
      return { texto: "Cancelado", tono: "neutro" };
    default:
      return { texto: String(d.estado), tono: "neutro" };
  }
}

/** Acción de cada fila de la bandeja (Figma 10: una por fila, secundaria; «Ver detalle» es terciaria). */
export type AccionDesembolso = "registrar" | "confirmar" | "resolver" | "detalle";

export function accionDeFila(d: Pick<DesembolsoVista, "estado" | "pagoPendiente">): AccionDesembolso {
  if (d.estado === "Programado") {
    return d.pagoPendiente ? "confirmar" : "registrar";
  }
  if (d.estado === "ConIncidencia") {
    return "resolver";
  }
  return "detalle";
}

export const ETIQUETA_ACCION: Record<AccionDesembolso, string> = {
  registrar: "Registrar pago",
  confirmar: "Confirmar",
  resolver: "Resolver",
  detalle: "Ver detalle",
};

/** Solo un desembolso pagado se puede marcar como fallido o devuelto (HU-20.2; D4). */
export function puedeMarcarIncidencia(d: Pick<DesembolsoVista, "estado">): boolean {
  return d.estado === "Pagado";
}

/** «Becario: Luis Pérez» o «Universidad: UCAB» (D3: el destinatario lo fija el calendario). */
export function textoDestinatario(d: Pick<DesembolsoVista, "destinatario" | "destinatarioNombre">): string {
  return `${d.destinatario === "Universidad" ? "Universidad" : "Becario"}: ${d.destinatarioNombre}`;
}

/** Estado del peldaño de la escalera; los cancelados no se muestran. */
export function estadoPeldano(estado: EstadoDesembolso): EstadoPeldano | null {
  switch (estado) {
    case "Pagado":
      return "pagado";
    case "ConIncidencia":
      return "incidencia";
    case "Programado":
    case "Aplazado":
      return "programado";
    default:
      return null;
  }
}

/** Modalidad del programa como la escribe la HU (S4 la envía como `Mensual`, `PorPeriodo` o `DirectoUniversidad`). */
export function etiquetaModalidad(modalidad: string | null): string {
  switch ((modalidad ?? "").replace(/_/g, "").toUpperCase()) {
    case "MENSUAL":
      return "Mensual";
    case "PORPERIODO":
      return "Por periodo";
    case "DIRECTOUNIVERSIDAD":
      return "Directo a la universidad";
    case "":
      return "Sin modalidad definida";
    default:
      return modalidad ?? "";
  }
}
