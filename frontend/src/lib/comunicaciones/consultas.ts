import type { TonoEstado } from "@/components/ui/Estado";
import type { BecaHistorialItemDto, HistorialBecasResponse } from "@/lib/contratos/s4-becas";
import type {
  AvisoConsultaTiempoRealDto,
  BandejaConsultasPaginadaDto,
  DetalleConsultaDto,
  EstadoConsulta,
  PostulacionPropiaResumenDto,
  ReferenciaConsultaPropia,
  RegistrarConsultaRequest,
  ResumenConsultaDto,
} from "@/lib/contratos/s6-comunicaciones";
import { normalizarTextoPlano } from "@/lib/comunicaciones/textoPlano";

export const MENSAJE_SIN_POSTULACION_NI_BECA =
  "Para enviar una consulta necesitas tener una postulación o una beca.";

export const MENSAJE_ELEGIR_REFERENCIA =
  "Elige la postulación o beca a la que se refiere tu consulta.";

export const MENSAJE_CONSULTA_VACIA =
  "Escribe el mensaje de tu consulta antes de enviarla.";

export const MENSAJE_ASUNTO_VACIO =
  "Escribe un asunto breve para tu consulta.";

export const MENSAJE_RESPUESTA_VACIA =
  "Escribe una respuesta antes de enviarla.";

export const MENSAJE_CONFLICTO_CONCURRENCIA =
  "Otro coordinador actualizó esta consulta mientras escribías. Recargamos la conversación y conservamos tu borrador.";

export const MENSAJE_SIN_CONSULTAS_PENDIENTES =
  "No hay consultas pendientes.";

export function normalizarEstadoConsulta(valor: EstadoConsulta | string): EstadoConsulta {
  const limpio = String(valor).trim().toUpperCase();
  if (limpio === "RESPONDIDA") {
    return "RESPONDIDA";
  }
  if (limpio === "CERRADA") {
    return "CERRADA";
  }
  return "ABIERTA";
}

export function presentacionEstadoConsulta(estado: EstadoConsulta | string): {
  etiqueta: string;
  tono: TonoEstado;
  codigo: EstadoConsulta;
} {
  const codigo = normalizarEstadoConsulta(estado);
  if (codigo === "RESPONDIDA") {
    return { etiqueta: "Respondida", tono: "acento", codigo };
  }
  if (codigo === "CERRADA") {
    return { etiqueta: "Cerrada", tono: "neutro", codigo };
  }
  return { etiqueta: "Abierta", tono: "info", codigo };
}

export function etiquetaRolMensaje(autorRol: string): string {
  const normalizado = autorRol.trim().toUpperCase();
  if (normalizado === "COORDINADOR") {
    return "Coordinación";
  }
  if (normalizado === "BECARIO") {
    return "Becario";
  }
  if (normalizado === "POSTULANTE") {
    return "Postulante";
  }
  return autorRol || "Usuario";
}

/**
 * Combina referencias propias provenientes de S3 (postulaciones) y S4 (historial de becas
 * por cédula del BECARIO, incluyendo becas en estado Inactiva según R30), tolerando
 * respuestas 403/vacías sin bloquear la pantalla.
 */
export function combinarReferenciasPropias(
  postulaciones: readonly PostulacionPropiaResumenDto[] | null | undefined,
  historialBecas: HistorialBecasResponse | readonly BecaHistorialItemDto[] | null | undefined
): ReferenciaConsultaPropia[] {
  const resultado: ReferenciaConsultaPropia[] = [];
  const vistas = new Set<string>();

  if (Array.isArray(postulaciones)) {
    for (const p of postulaciones) {
      const referenciaId = (p.id ?? p.postulacionId ?? "").trim();
      if (!referenciaId || vistas.has(`POSTULACION:${referenciaId}`)) {
        continue;
      }
      vistas.add(`POSTULACION:${referenciaId}`);
      const nombre = p.nombrePrograma ?? p.cicloNombre ?? "Postulación";
      const periodo = p.codigoPeriodo ? ` · ${p.codigoPeriodo}` : "";
      const estado = p.estado ?? "En curso";
      resultado.push({
        tipo: "POSTULACION",
        referenciaId,
        programaId: p.programaId ?? null,
        etiqueta: `Postulación · ${nombre}${periodo} (${estado})`,
        estado,
      });
    }
  }

  const itemsBeca: readonly BecaHistorialItemDto[] = Array.isArray(historialBecas)
    ? historialBecas
    : historialBecas && "items" in historialBecas && Array.isArray(historialBecas.items)
      ? historialBecas.items
      : [];

  for (const b of itemsBeca) {
    const referenciaId = (b.becaId ?? "").trim();
    if (!referenciaId || vistas.has(`BECA:${referenciaId}`)) {
      continue;
    }
    vistas.add(`BECA:${referenciaId}`);
    const estado = b.estado || "Activa";
    const periodo = b.periodo ? ` · ${b.periodo}` : "";
    resultado.push({
      tipo: "BECA",
      referenciaId,
      programaId: b.programaId ?? null,
      etiqueta: `Beca · ${b.nombrePrograma || "Programa"}${periodo} (${estado})`,
      estado,
    });
  }

  return resultado;
}

export type ModoSujetoConsulta = "VINCULADA" | "SIN_SUJETO";

export interface EntradaNuevaConsulta {
  asunto: string;
  mensaje: string;
  modoSujeto: ModoSujetoConsulta;
  referenciaSeleccionadaId: string;
  referenciasDisponibles: readonly ReferenciaConsultaPropia[];
  programaGeneralId?: string | null;
}

export interface ResultadoValidacionConsulta {
  valido: boolean;
  error: string | null;
  payload: RegistrarConsultaRequest | null;
}

export function validarNuevaConsulta(entrada: EntradaNuevaConsulta): ResultadoValidacionConsulta {
  const asunto = normalizarTextoPlano(entrada.asunto);
  const mensaje = normalizarTextoPlano(entrada.mensaje);

  if (entrada.modoSujeto === "VINCULADA") {
    if (entrada.referenciasDisponibles.length === 0) {
      return { valido: false, error: MENSAJE_SIN_POSTULACION_NI_BECA, payload: null };
    }
    if (!entrada.referenciaSeleccionadaId.trim()) {
      return { valido: false, error: MENSAJE_ELEGIR_REFERENCIA, payload: null };
    }
  }

  if (!asunto) {
    return { valido: false, error: MENSAJE_ASUNTO_VACIO, payload: null };
  }

  if (!mensaje) {
    return { valido: false, error: MENSAJE_CONSULTA_VACIA, payload: null };
  }

  if (entrada.modoSujeto === "SIN_SUJETO") {
    return {
      valido: true,
      error: null,
      payload: {
        asunto,
        mensaje,
        sujeto: null,
        programaId: entrada.programaGeneralId?.trim() || null,
      },
    };
  }

  const referencia = entrada.referenciasDisponibles.find(
    (item) => `${item.tipo}:${item.referenciaId}` === entrada.referenciaSeleccionadaId
  );
  if (!referencia) {
    return { valido: false, error: MENSAJE_ELEGIR_REFERENCIA, payload: null };
  }

  return {
    valido: true,
    error: null,
    payload: {
      asunto,
      mensaje,
      sujeto: {
        tipo: referencia.tipo,
        referenciaId: referencia.referenciaId,
      },
      programaId: referencia.programaId ?? null,
    },
  };
}

export function validarRespuestaConsulta(texto: string): {
  valido: boolean;
  error: string | null;
  textoLimpio: string;
} {
  const textoLimpio = normalizarTextoPlano(texto);
  if (!textoLimpio) {
    return { valido: false, error: MENSAJE_RESPUESTA_VACIA, textoLimpio: "" };
  }
  return { valido: true, error: null, textoLimpio };
}

export function normalizarBandejaConsultas(
  datos: unknown,
  paginaPorDefecto = 1,
  tamanoPorDefecto = 20
): BandejaConsultasPaginadaDto {
  if (Array.isArray(datos)) {
    return {
      items: datos as ResumenConsultaDto[],
      pagina: paginaPorDefecto,
      tamanoPagina: tamanoPorDefecto,
      total: datos.length,
    };
  }

  const objeto = (datos ?? {}) as Partial<BandejaConsultasPaginadaDto> & {
    totalRegistros?: number;
  };
  const items = Array.isArray(objeto.items) ? objeto.items : [];
  return {
    items,
    pagina: typeof objeto.pagina === "number" && objeto.pagina > 0 ? objeto.pagina : paginaPorDefecto,
    tamanoPagina:
      typeof objeto.tamanoPagina === "number" && objeto.tamanoPagina > 0
        ? objeto.tamanoPagina
        : tamanoPorDefecto,
    total:
      typeof objeto.total === "number"
        ? objeto.total
        : typeof objeto.totalRegistros === "number"
          ? objeto.totalRegistros
          : items.length,
  };
}

export function aplicarAvisoTiempoRealADetalle(
  actual: DetalleConsultaDto,
  aviso: AvisoConsultaTiempoRealDto
): DetalleConsultaDto {
  if (aviso.consultaId !== actual.consultaId) {
    return actual;
  }

  let mensajes = actual.mensajes;
  if (aviso.mensaje) {
    const yaExiste = actual.mensajes.some((m) => m.mensajeId === aviso.mensaje?.mensajeId);
    if (!yaExiste) {
      mensajes = [...actual.mensajes, aviso.mensaje];
    }
  }

  return {
    ...actual,
    estado: aviso.estado || actual.estado,
    version: Math.max(actual.version, aviso.version),
    actualizadaEnUtc: aviso.actualizadaEnUtc ?? actual.actualizadaEnUtc,
    cerradaEnUtc: aviso.cerradaEnUtc ?? actual.cerradaEnUtc,
    mensajes,
  };
}

export function resolverNombrePrograma(
  programaId: string | null | undefined,
  mapaProgramas: Readonly<Record<string, string>>
): string {
  if (!programaId) {
    return "Consulta general";
  }
  return mapaProgramas[programaId] ?? `Programa ${programaId.slice(0, 8)}`;
}
