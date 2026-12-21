import type { ReactNode } from "react";
import { avisoSuspensionBecario } from "@/components/becas/secciones/AvisoSuspensionBecario";
import { GestionEstadoBeca } from "@/components/becas/secciones/GestionEstadoBeca";
import { ResumenBecaSeccion } from "@/components/becas/secciones/ResumenBecaSeccion";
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
  // Cada bloque agrega aquí su entrada, una por línea (mostrar-*).
  // mostrar-gestion-estado-beca (RF-21, RF-22; Figma 19 y 21): aviso de suspensión del becario bajo la franja y
  // «Estado de la beca» del coordinador en la columna principal (los datos van en la lateral).
  { id: "suspension-becario", pestana: "mi-beca", orden: 5, roles: ["BECARIO"], componente: () => null, aviso: avisoSuspensionBecario },
  { id: "gestion-estado", pestana: "mi-beca", orden: 20, roles: ["COORDINADOR"], columna: "principal", componente: (ctx) => <GestionEstadoBeca ctx={ctx} /> },
];
