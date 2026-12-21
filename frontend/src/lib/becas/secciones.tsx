import type { ReactNode } from "react";
import { ResumenBecaSeccion } from "@/components/becas/secciones/ResumenBecaSeccion";
import { CompromisoBeca, avisoCompromiso } from "@/components/becas/secciones/CompromisoBeca";
import { ROLES_COMPROMISO } from "@/lib/ofertas/compromiso";
import { FranjaDesembolsos, SeccionDesembolsos } from "@/components/becas/secciones/SeccionDesembolsos";
import { SeccionDatosPago } from "@/components/becas/secciones/SeccionDatosPago";
import { ROLES_SECCION_DATOS_PAGO, ROLES_SECCION_DESEMBOLSOS } from "@/lib/desembolsos/roles";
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
  // mostrar-ofertas-compromiso-historial (HU-17.2): compromiso del becario y su firma desde el aviso de la franja; en la columna principal, con «Condiciones de permanencia» (Figma 09).
  { id: "compromiso", pestana: "mi-beca", orden: 20, roles: ROLES_COMPROMISO, columna: "principal", componente: (ctx) => <CompromisoBeca ctx={ctx} />, aviso: avisoCompromiso },
  // mostrar-desembolsos-pagos (RF-19, RF-20): escalera en la franja y pestañas «Desembolsos» y «Datos de pago».
  {
    id: "desembolsos",
    pestana: "desembolsos",
    orden: 10,
    roles: ROLES_SECCION_DESEMBOLSOS,
    columna: "principal",
    componente: (ctx) => <SeccionDesembolsos ctx={ctx} />,
    franja: (ctx) => FranjaDesembolsos({ ctx }),
  },
  {
    id: "datos-pago",
    pestana: "datos-pago",
    orden: 10,
    roles: ROLES_SECCION_DATOS_PAGO,
    columna: "principal",
    componente: (ctx) => <SeccionDatosPago ctx={ctx} />,
  },
  // Cada bloque agrega aquí su entrada, una por línea (mostrar-*).
];
