import type { ReactNode } from "react";
import { avisoSuspensionBecario } from "@/components/becas/secciones/AvisoSuspensionBecario";
import { GestionEstadoBeca } from "@/components/becas/secciones/GestionEstadoBeca";
import { ReporteAcademicoSeccion } from "@/components/becas/secciones/ReporteAcademico";
import { LineaTiempoSeccion } from "@/components/becas/secciones/LineaTiempo";
import { ResumenBecaSeccion } from "@/components/becas/secciones/ResumenBecaSeccion";
import { CompromisoBeca, avisoCompromiso } from "@/components/becas/secciones/CompromisoBeca";
import { ROLES_COMPROMISO } from "@/lib/ofertas/compromiso";
import { FranjaDesembolsos, SeccionDesembolsos } from "@/components/becas/secciones/SeccionDesembolsos";
import { SeccionDatosPago } from "@/components/becas/secciones/SeccionDatosPago";
import { ROLES_SECCION_DATOS_PAGO, ROLES_SECCION_DESEMBOLSOS } from "@/lib/desembolsos/roles";
import { CondicionesPermanencia } from "@/components/becas/secciones/CondicionesPermanencia";
import { ROLES_SECCION_PERMANENCIA } from "@/lib/permanencia/becario";
import { RenovacionSeccion, avisoRenovacion } from "@/components/becas/secciones/RenovacionSeccion";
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
  // RF-24 (mostrar-reportes-academicos): S5 solo da lectura al becario dueño y al coordinador del programa.
  {
    id: "reporte-academico",
    pestana: "reporte-academico",
    orden: 10,
    roles: ["BECARIO", "COORDINADOR"],
    columna: "principal",
    componente: (ctx) => <ReporteAcademicoSeccion ctx={ctx} />,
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
  // Línea de tiempo (RF-28 · HU-28.1, mostrar-linea-tiempo): solo los roles que S6 admite; Dirección y Finanzas recibirían 403.
  // Va en la columna lateral de 360 de Figma 09 (nodo 26:768).
  { id: "linea-tiempo", pestana: "mi-beca", orden: 50, roles: ["BECARIO", "COORDINADOR"], columna: "lateral", componente: (ctx) => <LineaTiempoSeccion ctx={ctx} /> },
  // Cada bloque agrega aquí su entrada, una por línea (mostrar-*).
  // mostrar-gestion-estado-beca (RF-21, RF-22; Figma 19 y 21): aviso de suspensión del becario bajo la franja y
  // «Estado de la beca» del coordinador en la columna principal (los datos van en la lateral).
  { id: "suspension-becario", pestana: "mi-beca", orden: 5, roles: ["BECARIO"], componente: () => null, aviso: avisoSuspensionBecario },
  { id: "gestion-estado", pestana: "mi-beca", orden: 20, roles: ["COORDINADOR"], columna: "principal", componente: (ctx) => <GestionEstadoBeca ctx={ctx} /> },
  { id: "permanencia", pestana: "mi-beca", orden: 20, roles: ROLES_SECCION_PERMANENCIA, columna: "principal", componente: (ctx) => <CondicionesPermanencia ctx={ctx} /> }, // RF-25, mostrar-permanencia
  {
    // RF-26 (mostrar-renovacion): S4 solo responde al becario titular y al coordinador del programa.
    id: "renovacion",
    pestana: "renovacion",
    orden: 10,
    roles: ["BECARIO", "COORDINADOR"],
    columna: "principal",
    componente: (ctx) => <RenovacionSeccion ctx={ctx} />,
    aviso: (ctx) => avisoRenovacion(ctx),
  },
];
