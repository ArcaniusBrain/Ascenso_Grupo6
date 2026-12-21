import type {
  FormatoExportacion,
  SolicitarExportacionAuditoriaRequest,
  TipoExportacionAuditoria,
} from "@/lib/contratos/s6-fondos-auditoria";

/**
 * Presentación de la exportación para auditoría (RF-36 · HU-36.1): opciones del formulario y cuerpo del `POST`.
 * La autorización (solo Dirección) y los mensajes los decide S6; aquí no se filtra ni se valida nada de negocio.
 */

export const RUTA_EXPORTACIONES_AUDITORIA = "/api/v1/reportes/auditoria/exportaciones";

/** Valor del selector «Programa» que significa «todos los programas» (el `POST` va sin `programaId`). */
export const VALOR_TODOS_LOS_PROGRAMAS = "todos";
export const ETIQUETA_TODOS_LOS_PROGRAMAS = "Todos los programas";

export const MENSAJE_SIN_EXPORTACIONES = "Todavía no pediste exportaciones en esta sesión.";
export const MENSAJE_ERROR_EXPORTAR = "No se pudo solicitar la exportación para auditoría.";

export const OPCIONES_INFORMACION: { valor: TipoExportacionAuditoria; etiqueta: string }[] = [
  { valor: "USO_FONDOS", etiqueta: "Uso de los fondos" },
  { valor: "REGISTRO_DECISIONES", etiqueta: "Registro de decisiones" },
];

export function etiquetaTipoAuditoria(tipo: TipoExportacionAuditoria | null): string {
  return OPCIONES_INFORMACION.find((o) => o.valor === tipo)?.etiqueta ?? (tipo ?? "");
}

export function opcionesPrograma(programas: readonly { id: string; nombre: string }[]): { valor: string; etiqueta: string }[] {
  return [
    { valor: VALOR_TODOS_LOS_PROGRAMAS, etiqueta: ETIQUETA_TODOS_LOS_PROGRAMAS },
    ...programas.map((p) => ({ valor: p.id, etiqueta: p.nombre })),
  ];
}

/** Nombre del programa para la lista; sin programa es «Todos los programas»; si no está en S2, el identificador. */
export function nombrePrograma(programas: readonly { id: string; nombre: string }[], programaId: string | null): string {
  if (!programaId) {
    return ETIQUETA_TODOS_LOS_PROGRAMAS;
  }
  return programas.find((p) => p.id.toLowerCase() === programaId.toLowerCase())?.nombre ?? programaId;
}

export function construirSolicitudAuditoria(
  tipo: TipoExportacionAuditoria,
  programa: string,
  formato: FormatoExportacion
): SolicitarExportacionAuditoriaRequest {
  return programa && programa !== VALOR_TODOS_LOS_PROGRAMAS ? { tipo, programaId: programa, formato } : { tipo, formato };
}
