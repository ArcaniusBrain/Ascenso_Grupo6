import { ErrorApiAscenso } from "@/lib/bff/client";
import { formatearMoneda } from "@/lib/formato";
import type {
  MontoPorMoneda,
  ReporteInstitucionalDto,
  SolicitarReporteInstitucionalRequest,
  TipoDesgloseInstitucional,
} from "@/lib/contratos/s6";

/**
 * Lógica de presentación del reporte consolidado institucional (RF-34 · HU-34.1), separada del componente
 * para probarla sin navegador. Las cifras las calcula S6; aquí solo se arman la solicitud, las opciones de
 * desglose, los mensajes y la espera no bloqueante.
 */

export const MENSAJE_PREPARANDO = "El reporte se está preparando.";
export const MENSAJE_SIN_DESGLOSE_MONETARIO = "No se desglosa por universidad ni por carrera";
const MENSAJE_SIN_DATOS_UNIVERSIDAD = "No hay datos para la universidad seleccionada.";

export interface OpcionDesglose {
  valor: string;
  etiqueta: string;
}

export interface UniversidadConCarreras {
  id: string;
  nombre: string;
  carreras: string[];
}

export function construirSolicitud(
  desglose: TipoDesgloseInstitucional,
  valor: string
): SolicitarReporteInstitucionalRequest {
  return desglose === "NINGUNO" ? { desglose } : { desglose, valor: valor.trim() };
}

/** Valores del segundo selector: periodos del calendario (HU-38.1) y universidades y carreras de los convenios (HU-14.1). */
export function opcionesDeValor(
  desglose: TipoDesgloseInstitucional,
  periodos: readonly string[],
  universidades: readonly UniversidadConCarreras[]
): OpcionDesglose[] {
  switch (desglose) {
    case "PERIODO":
      return periodos.map((codigo) => ({ valor: codigo, etiqueta: codigo }));
    case "UNIVERSIDAD":
      return universidades.map((u) => ({ valor: u.id, etiqueta: u.nombre }));
    case "CARRERA": {
      const nombres = new Map<string, string>();
      for (const universidad of universidades) {
        for (const carrera of universidad.carreras) {
          const clave = carrera.trim().toLocaleLowerCase("es");
          if (clave && !nombres.has(clave)) {
            nombres.set(clave, carrera.trim());
          }
        }
      }
      return [...nombres.values()]
        .sort((a, b) => a.localeCompare(b, "es"))
        .map((nombre) => ({ valor: nombre, etiqueta: nombre }));
    }
    default:
      return [];
  }
}

/** Mensaje que muestra la vista para la solicitud: el de S6 tal cual, con el nombre de la universidad cuando aplica. */
export function mensajeVisible(
  reporte: ReporteInstitucionalDto,
  universidades: readonly UniversidadConCarreras[] = []
): string | null {
  if (reporte.estado === "PREPARANDO") {
    return reporte.mensaje ?? MENSAJE_PREPARANDO;
  }

  const mensaje = reporte.mensaje ?? reporte.cifras?.mensajeSinDatos ?? null;
  if (mensaje === MENSAJE_SIN_DATOS_UNIVERSIDAD && reporte.valorDesglose) {
    const nombre = universidades.find((u) => u.id === reporte.valorDesglose)?.nombre;
    return nombre ? `No hay datos para la universidad ${nombre}.` : mensaje;
  }

  return mensaje;
}

export interface TarjetaCifra {
  id: "postulantes" | "becarios" | "gestionado" | "desembolsado";
  etiqueta: string;
  valor: string;
  /** El dato no aplica en este desglose (dinero por universidad o carrera): se muestra como nota, no como cifra. */
  noAplica: boolean;
}

function textoMontos(montos: MontoPorMoneda[] | null): string {
  if (!montos) {
    return MENSAJE_SIN_DESGLOSE_MONETARIO;
  }
  if (montos.length === 0) {
    return formatearMoneda(0, "USD");
  }
  return montos.map((m) => formatearMoneda(m.monto, m.moneda)).join(" · ");
}

/** Las cuatro cifras de HU-34.1; vacío si el reporte no está listo (sin cifras de otro valor). */
export function tarjetasCifras(reporte: ReporteInstitucionalDto): TarjetaCifra[] {
  if (reporte.estado !== "LISTO" || !reporte.cifras) {
    return [];
  }

  const c = reporte.cifras;
  return [
    { id: "postulantes", etiqueta: "Postulantes", valor: c.totalPostulantes.toLocaleString("es-VE"), noAplica: false },
    { id: "becarios", etiqueta: "Becarios activos", valor: c.becariosActivos.toLocaleString("es-VE"), noAplica: false },
    {
      id: "gestionado",
      etiqueta: "Presupuesto gestionado",
      valor: textoMontos(c.presupuestoGestionado),
      noAplica: c.presupuestoGestionado === null,
    },
    {
      id: "desembolsado",
      etiqueta: "Presupuesto desembolsado",
      valor: textoMontos(c.presupuestoDesembolsado),
      noAplica: c.presupuestoDesembolsado === null,
    },
  ];
}

export interface ErrorReporte {
  accesoDenegado: boolean;
  mensaje: string;
}

/** Traduce el error de S6: 403 es acceso denegado sin cifras; el resto muestra el detalle tal cual. */
export function interpretarError(error: unknown): ErrorReporte {
  if (error instanceof ErrorApiAscenso) {
    return { accesoDenegado: error.status === 403, mensaje: error.message };
  }
  return { accesoDenegado: false, mensaje: "No se pudo consultar el reporte consolidado institucional." };
}

export interface OpcionesEspera {
  consultar: (solicitudId: string) => Promise<ReporteInstitucionalDto>;
  solicitudId: string;
  alActualizar?: (reporte: ReporteInstitucionalDto) => void;
  intervaloMs?: number;
  intentosMaximos?: number;
  senal?: AbortSignal;
  dormir?: (ms: number, senal?: AbortSignal) => Promise<void>;
}

function dormirCancelable(ms: number, senal?: AbortSignal): Promise<void> {
  return new Promise((resolver) => {
    if (senal?.aborted) {
      resolver();
      return;
    }
    const temporizador = setTimeout(resolver, ms);
    senal?.addEventListener(
      "abort",
      () => {
        clearTimeout(temporizador);
        resolver();
      },
      { once: true }
    );
  });
}

/**
 * Sondeo corto y no bloqueante hasta que el reporte deja de estar en preparación (HU-34.1 E10, FA-2).
 * Se detiene al cancelar la señal (por ejemplo, al salir de la vista) sin dejar temporizadores activos.
 */
export async function esperarReporte({
  consultar,
  solicitudId,
  alActualizar,
  intervaloMs = 1000,
  intentosMaximos = 120,
  senal,
  dormir = dormirCancelable,
}: OpcionesEspera): Promise<ReporteInstitucionalDto | null> {
  let ultimo: ReporteInstitucionalDto | null = null;

  for (let intento = 0; intento < intentosMaximos; intento++) {
    if (senal?.aborted) {
      return ultimo;
    }

    ultimo = await consultar(solicitudId);
    if (senal?.aborted) {
      return ultimo;
    }

    alActualizar?.(ultimo);
    if (ultimo.estado !== "PREPARANDO") {
      return ultimo;
    }

    await dormir(intervaloMs, senal);
  }

  return ultimo;
}
