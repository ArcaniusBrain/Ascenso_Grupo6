import type { TonoEstado } from "@/components/ui/Estado";
import type { PostulacionCandidataDto } from "@/lib/contratos/s4-ofertas";

/**
 * Situación visible de las ofertas (mostrar-ofertas-compromiso-historial, design «Coordinador — bandeja» y «Mis
 * ofertas»). El estado y si se puede generar una oferta los decide S4; aquí solo se presentan.
 */

const SOLO_FECHA = /^(\d{4})-(\d{2})-(\d{2})/;

/** «15/10/2026», como en los literales de S4 (design D8). Una fecha sin hora no pasa por la zona del dispositivo. */
export function fechaNumerica(iso: string): string {
  const m = SOLO_FECHA.exec(iso);
  return m ? `${m[3]}/${m[2]}/${m[1]}` : iso;
}

export interface Situacion {
  texto: string;
  tono: TonoEstado;
}

/** Situación de una oferta por su estado visible: el color sube con el avance; vencida o rechazada, en gris. */
export function situacionOferta(estado: string, fechaLimite: string): Situacion {
  switch (estado.trim().toUpperCase()) {
    case "PENDIENTE":
      return { texto: `Pendiente hasta ${fechaNumerica(fechaLimite)}`, tono: "acento" };
    case "ACEPTADA":
      return { texto: "Aceptada", tono: "exito" };
    case "RECHAZADA":
      return { texto: "Rechazada", tono: "neutro" };
    case "EXPIRADA":
      return { texto: "Expirada", tono: "neutro" };
    default:
      return { texto: estado, tono: "neutro" };
  }
}

/** «En evaluación», «Retirada»: el estado de la postulación como lo escribe la HU. */
export function etiquetaEstadoPostulacion(estado: string): string {
  return estado === "EnEvaluacion" ? "En evaluación" : estado.replace(/([a-z])([A-Z])/g, "$1 $2");
}

/** Situación de una fila de la bandeja: la de su oferta o, sin oferta, «Sin oferta» (o el estado de la postulación). */
export function situacionCandidata(c: PostulacionCandidataDto): Situacion {
  if (c.oferta) {
    return situacionOferta(c.oferta.estado, c.oferta.fechaLimite);
  }
  if (c.estadoPostulacion !== "EnEvaluacion") {
    return { texto: etiquetaEstadoPostulacion(c.estadoPostulacion), tono: "neutro" };
  }
  return { texto: "Sin oferta", tono: "neutro" };
}

/** Acción de la fila: «Generar oferta» solo si S4 lo permite; «Ver oferta» si ya hay una; ninguna en otro caso. */
export function accionCandidata(c: PostulacionCandidataDto): { tipo: "generar" } | { tipo: "ver"; ofertaId: string } | null {
  if (c.puedeGenerarOferta) {
    return { tipo: "generar" };
  }
  return c.oferta ? { tipo: "ver", ofertaId: c.oferta.ofertaId } : null;
}

/** Cifras de la franja de la bandeja (Figma 08: «Ofertas pendientes»). */
export function cifrasBandeja(candidatas: readonly PostulacionCandidataDto[]): {
  seleccionadas: number;
  pendientes: number;
  aceptadas: number;
} {
  const conEstado = (e: string) => candidatas.filter((c) => c.oferta?.estado.toUpperCase() === e).length;
  return { seleccionadas: candidatas.length, pendientes: conEstado("PENDIENTE"), aceptadas: conEstado("ACEPTADA") };
}

/** Nombre de la fila; «—» si la persona aún no está proyectada en S4 (H9). */
export function nombreCandidata(c: PostulacionCandidataDto): string {
  return c.nombrePostulante?.trim() || "—";
}
