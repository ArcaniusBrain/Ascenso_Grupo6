import type { TonoEstado } from "@/components/ui/Estado";
import type { EstadoCompromisoBecaDto } from "@/lib/contratos/s4-ofertas";

/**
 * Compromiso de la beca (HU-17.2; design «Becario titular y coordinador — sección Compromiso»). Si se ofrece firmar lo
 * decide S4 (`puedeFirmar`: titular de una beca Otorgada con el compromiso pendiente).
 */

const DESFASE_NEGOCIO_MS = -4 * 60 * 60 * 1000;

/** «20/10/2026» de una fecha con hora, en la zona de negocio (UTC-4, R20). */
export function fechaEnNegocio(isoConHora: string): string {
  const fecha = new Date(isoConHora);
  if (Number.isNaN(fecha.getTime())) {
    return isoConHora;
  }
  const [a, m, d] = new Date(fecha.getTime() + DESFASE_NEGOCIO_MS).toISOString().slice(0, 10).split("-");
  return `${d}/${m}/${a}`;
}

export interface VistaCompromiso {
  estado: { texto: string; tono: TonoEstado };
  /** Frase bajo el estado; null si no hace falta. */
  texto: string | null;
  /** Mostrar las condiciones (si las hay): pendiente o firmado. */
  mostrarCondiciones: boolean;
  /** Ofrecer «Acepto y firmo». */
  ofrecerFirma: boolean;
}

/** Texto de interfaz del aviso de la franja de «Mi beca» cuando hay que firmar. */
export const AVISO_FIRMA_PENDIENTE = "Tu compromiso está pendiente de firma. Tus desembolsos no inician hasta que lo firmes.";

export function vistaCompromiso(dto: EstadoCompromisoBecaDto, esTitular: boolean): VistaCompromiso {
  if (dto.estadoCompromiso === "NoExigido" || !dto.exigeCompromiso) {
    return {
      estado: { texto: "No exigido", tono: "neutro" },
      texto: esTitular ? "Tu programa no exige compromiso." : "El programa no exige compromiso.",
      mostrarCondiciones: false,
      ofrecerFirma: false,
    };
  }
  if (dto.firmado || dto.estadoCompromiso === "Firmado") {
    return {
      estado: {
        texto: dto.firmadoEnUtc ? `Firmado el ${fechaEnNegocio(dto.firmadoEnUtc)}` : "Firmado",
        tono: "exito",
      },
      texto: null,
      mostrarCondiciones: true,
      ofrecerFirma: false,
    };
  }
  const estadoBeca = dto.estadoBeca.trim();
  const otorgada = estadoBeca.toUpperCase() === "OTORGADA";
  return {
    estado: { texto: "Pendiente de firma", tono: "alerta" },
    texto: !otorgada
      ? // HU-17.2 Escenario 6: no se permite firmar y se muestra el estado actual de la beca.
        `El compromiso ya no se puede firmar porque la beca está ${estadoBeca}.`
      : esTitular
        ? AVISO_FIRMA_PENDIENTE
        : "La persona aún no ha firmado el compromiso.",
    mostrarCondiciones: true,
    ofrecerFirma: dto.puedeFirmar && esTitular && otorgada,
  };
}

/** Quién ve la sección «Compromiso» (design D7): la titular (aún POSTULANTE si S1 no cambió su rol, H7) y la coordinación. */
export const ROLES_COMPROMISO = ["BECARIO", "POSTULANTE", "COORDINADOR"] as const;
