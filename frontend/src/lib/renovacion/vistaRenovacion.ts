import type { RenovacionBecaDto, SolicitudRenovacionDto, VentanaRenovacionDto } from "@/lib/contratos/s4-renovacion";
import { formatearFechaCorta } from "@/lib/formato";

/** El día de cierre de la ventana se incluye hasta las 23:59 en UTC-4 (R20): «15 dic 2026, 23:59». */
export function formatearCierre(cierre: string): string {
  return `${formatearFechaCorta(cierre)}, 23:59`;
}

/** Literal de HU-26.1 FA-4 (cubre E6 y HU-26.2 E11). */
export const SOLO_BECA_ACTIVA = "Solo puedes solicitar la renovación con una beca activa.";

/** Literal de HU-26.1 FA-3 (E5, E8, E11). */
export function ventanaNoAbierta(periodo: string): string {
  return `La ventana de renovación para ${periodo} no está abierta.`;
}

/** Texto del aviso de Figma 09 (nodo 26:731). */
export function textoAvisoRenovacion(ventana: Pick<VentanaRenovacionDto, "cierre">): string {
  return `La ventana de renovación está abierta hasta el ${formatearCierre(ventana.cierre)}. La renovación no es automática: debes solicitarla.`;
}

/** Texto de la solicitud ya enviada (propuesto; HU-26.1 paso 7 «registra la solicitud como pendiente»). */
export function textoSolicitud(solicitud: Pick<SolicitudRenovacionDto, "estado" | "codigoPeriodo">, esTitular: boolean): string {
  const periodo = solicitud.codigoPeriodo;
  switch (solicitud.estado.trim().toUpperCase()) {
    case "PENDIENTE":
      return esTitular
        ? `Tu solicitud de renovación para ${periodo} quedó registrada como pendiente.`
        : `La solicitud de renovación para ${periodo} está pendiente de revisión.`;
    case "APROBADA":
      return esTitular ? `Tu renovación para ${periodo} fue aprobada.` : `La renovación para ${periodo} fue aprobada.`;
    case "RECHAZADA":
      return esTitular
        ? `Tu solicitud de renovación para ${periodo} fue rechazada.`
        : `La solicitud de renovación para ${periodo} fue rechazada.`;
    default:
      return `Solicitud de renovación para ${periodo}.`;
  }
}

export type TipoVistaRenovacion = "conSolicitud" | "sinVentana" | "becaNoActiva" | "ventanaNoAbierta" | "puedeSolicitar";

export interface VistaRenovacion {
  tipo: TipoVistaRenovacion;
  /** Texto principal de la sección (mensaje literal del sistema cuando no se puede solicitar). */
  mensaje: string;
  ventana: VentanaRenovacionDto | null;
  solicitud: SolicitudRenovacionDto | null;
  /** Acción que corresponde a quien mira: el titular solicita; el coordinador revisa la solicitud pendiente. */
  accion: "solicitar" | "revisar" | null;
  /** El aviso de «Mi beca» (Figma 09) solo se pinta para el titular con la ventana abierta y sin solicitud. */
  mostrarAviso: boolean;
}

/**
 * Decide qué ve cada rol en la renovación de una beca (design §3), en el orden del dominio
 * (`Beca.ValidarSolicitudRenovacion`). El cliente no calcula si la ventana está abierta: usa `estadoVentana` de S4,
 * calculado en UTC-4 (Anexo A HU-26.1).
 */
export function calcularVistaRenovacion(dto: RenovacionBecaDto, opciones: { esTitular: boolean }): VistaRenovacion {
  const { esTitular } = opciones;
  const { ventana, solicitud } = dto;

  if (solicitud) {
    const pendiente = solicitud.estado.trim().toUpperCase() === "PENDIENTE";
    return {
      tipo: "conSolicitud",
      mensaje: textoSolicitud(solicitud, esTitular),
      ventana,
      solicitud,
      accion: !esTitular && pendiente ? "revisar" : null,
      mostrarAviso: false,
    };
  }

  if (!ventana) {
    return {
      tipo: "sinVentana",
      mensaje: dto.mensaje ?? "Aún no hay una ventana de renovación definida para tu programa.",
      ventana: null,
      solicitud: null,
      accion: null,
      mostrarAviso: false,
    };
  }

  if (dto.estadoBeca.trim().toUpperCase() !== "ACTIVA") {
    return { tipo: "becaNoActiva", mensaje: SOLO_BECA_ACTIVA, ventana, solicitud: null, accion: null, mostrarAviso: false };
  }

  if (ventana.estadoVentana.trim().toUpperCase() !== "ABIERTA") {
    return {
      tipo: "ventanaNoAbierta",
      mensaje: ventanaNoAbierta(ventana.codigoPeriodo),
      ventana,
      solicitud: null,
      accion: null,
      mostrarAviso: false,
    };
  }

  return {
    tipo: "puedeSolicitar",
    mensaje: esTitular
      ? textoAvisoRenovacion(ventana)
      : `La ventana de renovación está abierta hasta el ${formatearCierre(ventana.cierre)}. El becario todavía no solicitó la renovación.`,
    ventana,
    solicitud: null,
    accion: esTitular ? "solicitar" : null,
    mostrarAviso: esTitular,
  };
}
