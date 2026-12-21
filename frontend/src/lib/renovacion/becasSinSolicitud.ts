import type { TonoEstado } from "@/components/ui/Estado";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import type { BecaSinSolicitudDto, BecasSinSolicitudDto } from "@/lib/contratos/s4-renovacion";

/** Literal de HU-26.2 E6, que S4 devuelve en `mensaje` cuando no hay filas. */
export const TODAS_SOLICITARON = "Todas las becas activas del programa solicitaron la renovación.";

/** Nota del cierre mientras la ventana no cerró (propuesto; R38, DDD-08). */
export const NOTA_CIERRE = "Al cerrar la ventana, las becas activas sin solicitud ni excepción quedan Inactiva.";

/**
 * La excepción solo se registra sobre una beca *Activa* sin excepción (design §7): después del cierre la beca ya no
 * está activa y la fila se muestra sin acción (HU-26.2 E4).
 */
export function admiteExcepcion(fila: Pick<BecaSinSolicitudDto, "estado" | "tieneExcepcion">): boolean {
  return fila.estado.trim().toUpperCase() === "ACTIVA" && !fila.tieneExcepcion;
}

export interface FilaBecaSinSolicitud {
  id: string;
  becario: string;
  estado: { texto: string; tono: TonoEstado };
  excepcion: string;
  admiteExcepcion: boolean;
}

export function filaBecaSinSolicitud(fila: BecaSinSolicitudDto): FilaBecaSinSolicitud {
  return {
    id: fila.becaId,
    becario: fila.nombreBecario,
    estado: { texto: etiquetaEstadoBeca(fila.estado), tono: tonoEstadoBeca(fila.estado) },
    excepcion: fila.tieneExcepcion ? "Con excepción" : "Sin excepción",
    admiteExcepcion: admiteExcepcion(fila),
  };
}

export interface VistaBecasSinSolicitud {
  filas: FilaBecaSinSolicitud[];
  /** Mensaje de S4 sin filas (E6). */
  vacio: string;
  /** Nota del cierre automático, o null si la ventana ya cerró. */
  nota: string | null;
}

export function vistaBecasSinSolicitud(dto: BecasSinSolicitudDto): VistaBecasSinSolicitud {
  return {
    filas: dto.items.map(filaBecaSinSolicitud),
    vacio: dto.mensaje ?? TODAS_SOLICITARON,
    nota: dto.estadoVentana.trim().toUpperCase() === "CERRADA" ? null : NOTA_CIERRE,
  };
}
