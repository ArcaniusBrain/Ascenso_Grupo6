import type { ReactNode } from "react";
import { ResumenBecaSeccion } from "@/components/becas/secciones/ResumenBecaSeccion";
import { accionSolicitarPausa, SeccionPausa } from "@/components/becas/secciones/SeccionPausa";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";
import type { EntradaConAlcance } from "@/lib/becas/pestanas";

/** Lo que recibe cada sección de «Mi beca». */
export interface ContextoSeccion {
  beca: ResumenBecaDto;
  usuario: UsuarioSesionPublico;
  /** La persona es la titular de la beca (rol becario o postulante que ya aceptó la oferta). */
  esTitular: boolean;
  /** Periodo actual del calendario de S2, o null si la persona no puede consultarlo. */
  periodoActual: string | null;
}

type Contenido = (ctx: ContextoSeccion) => ReactNode | Promise<ReactNode>;

/**
 * Entrada de una sección de «Mi beca» (design §6 y §10 de `preparar-base-frontend-becas`). Cada bloque agrega UNA
 * entrada en `SECCIONES_BECA` y su componente en `components/becas/secciones/`; ningún bloque toca `DetalleBeca`.
 */
export interface EntradaSeccion extends EntradaConAlcance {
  /** Contenido de la sección dentro de su pestaña. */
  componente: Contenido;
  /** Botón SECUNDARIO sobre color en la franja (por ejemplo «Solicitar pausa»); null si no aplica. */
  accionFranja?: Contenido;
  /** Aviso a todo el ancho con la única acción primaria de la vista; se muestra solo el primero con contenido. */
  aviso?: Contenido;
  /** Contenido bajo la portada de la franja (por ejemplo la escalera de desembolsos). */
  franja?: Contenido;
  /**
   * Columna dentro de la pestaña (Figma 09 y 19): `principal` (por defecto, la ancha) o `lateral` (22,5 rem a la derecha
   * desde `lg`, por ejemplo «Línea de tiempo» o «Datos de la beca»).
   */
  columna?: "principal" | "lateral";
}

export const ROLES_TITULAR = ["BECARIO", "POSTULANTE"] as const;
export const ROLES_GESTION = ["COORDINADOR", "DIRECCION", "FINANZAS"] as const;

export const SECCIONES_BECA: EntradaSeccion[] = [
  {
    id: "resumen",
    pestana: "mi-beca",
    orden: 10,
    roles: [...ROLES_TITULAR, ...ROLES_GESTION],
    columna: "lateral",
    componente: (ctx) => <ResumenBecaSeccion ctx={ctx} />,
  },
  {
    // mostrar-pausa (RF-27): panel «Pausa» en «Mi beca» y «Solicitar pausa» en la franja (Figma 09). Dirección y
    // Finanzas no la ven: S4 solo autoriza al titular y al coordinador del programa (Anexo B #2 abierto).
    id: "pausa",
    pestana: "mi-beca",
    orden: 30,
    roles: ["BECARIO", "COORDINADOR"],
    // En la columna ancha: la lista de solicitudes con su justificación no cabe en la lateral de 22,5 rem.
    columna: "principal",
    componente: (ctx) => <SeccionPausa ctx={ctx} />,
    accionFranja: (ctx) => accionSolicitarPausa(ctx),
  },
  // Cada bloque agrega aquí su entrada, una por línea (mostrar-*).
];
