import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";
import { formatearFechaCorta, formatearFechaHora } from "@/lib/formato";
import { montoDetalle } from "@/lib/linea-tiempo/presentacion";

/** Un campo del detalle con su nombre legible; `lista` cuando el valor es un arreglo (condiciones incumplidas). */
export interface CampoDetalle {
  clave: string;
  etiqueta: string;
  valor: string;
  lista?: string[];
}

type Formato = "texto" | "siNo" | "fecha" | "fechaHora" | "lista" | { codigos: Record<string, string> };

interface DefinicionCampo {
  etiqueta: string;
  formato: Formato;
}

/** Códigos de `motivo` del paso a Inactiva, con las palabras de la regla de HU-28.1 (design D5). */
const MOTIVOS: Record<string, string> = {
  SIN_SOLICITUD: "Beca no renovada: no se solicitó la renovación",
  RENOVACION_RECHAZADA: "Beca no renovada: renovación rechazada",
  PAUSA_VENCIDA: "Pausa vencida sin reactivar",
};

/** Nombres y formatos de los campos de la lista blanca de S6, en el orden en que se muestran (design D5). */
const CAMPOS: [string, DefinicionCampo][] = [
  ["periodo", { etiqueta: "Periodo", formato: "texto" }],
  ["codigoPeriodo", { etiqueta: "Periodo", formato: "texto" }],
  ["fecha", { etiqueta: "Fecha del pago", formato: "fecha" }],
  ["metodo", { etiqueta: "Método de pago", formato: "texto" }],
  ["destinatario", { etiqueta: "Destinatario", formato: "texto" }],
  ["tipoIncidencia", { etiqueta: "Incidencia", formato: "texto" }],
  ["fechaIncidenciaUtc", { etiqueta: "Fecha de la incidencia", formato: "fecha" }],
  ["resolucionIncidencia", { etiqueta: "Resuelve una incidencia", formato: "siNo" }],
  ["descripcionResolucion", { etiqueta: "Resolución", formato: "texto" }],
  ["exigeCompromiso", { etiqueta: "Exige compromiso", formato: "siNo" }],
  ["firmadoEnUtc", { etiqueta: "Firmado el", formato: "fechaHora" }],
  [
    "origen",
    {
      etiqueta: "Origen del reporte",
      formato: {
        codigos: {
          BECARIO: "Becario",
          ENLACE_UNIVERSIDAD: "Enlace de universidad",
          API_UNIVERSIDAD: "Sistema de la universidad",
        },
      },
    },
  ],
  ["tardio", { etiqueta: "Entregado fuera de plazo", formato: "siNo" }],
  ["resultado", { etiqueta: "Resultado", formato: { codigos: { CUMPLE: "Cumple", NO_CUMPLE: "No cumple" } } }],
  ["condicionesIncumplidas", { etiqueta: "Condiciones incumplidas", formato: "lista" }],
  ["accionRequerida", { etiqueta: "Acción requerida", formato: "texto" }],
  ["fechaRevision", { etiqueta: "Fecha de revisión", formato: "fecha" }],
  ["indefinida", { etiqueta: "Suspensión indefinida", formato: "siNo" }],
  ["incumplimientoGrave", { etiqueta: "Incumplimiento grave", formato: "siNo" }],
  ["motivo", { etiqueta: "Motivo", formato: { codigos: MOTIVOS } }],
];

const DEFINICIONES = new Map(CAMPOS);
const POSICION = new Map(CAMPOS.map(([clave], i) => [clave, i]));

/** «siguientePaso» → «Siguiente paso»: una clave sin nombre en la tabla se muestra separada en palabras. */
export function claveEnPalabras(clave: string): string {
  const palabras = clave
    .replace(/([a-záéíóúñ0-9])([A-Z])/g, "$1 $2")
    .replace(/[_-]+/g, " ")
    .trim()
    .toLowerCase();
  return palabras.charAt(0).toUpperCase() + palabras.slice(1);
}

function siNo(texto: string): string {
  const v = texto.trim().toLowerCase();
  if (v === "true") {
    return "Sí";
  }
  if (v === "false") {
    return "No";
  }
  return texto;
}

function leerLista(texto: string): string[] {
  try {
    const leido: unknown = JSON.parse(texto);
    if (Array.isArray(leido)) {
      return leido.map((v) => (typeof v === "string" ? v : JSON.stringify(v)));
    }
  } catch {
    // No es JSON: se muestra como un solo elemento.
  }
  return [texto];
}

function formatear(clave: string, texto: string, formato: Formato): CampoDetalle {
  const etiqueta = DEFINICIONES.get(clave)?.etiqueta ?? claveEnPalabras(clave);
  if (formato === "siNo") {
    return { clave, etiqueta, valor: siNo(texto) };
  }
  if (formato === "fecha") {
    return { clave, etiqueta, valor: formatearFechaCorta(texto) };
  }
  if (formato === "fechaHora") {
    return { clave, etiqueta, valor: formatearFechaHora(texto) };
  }
  if (formato === "lista") {
    const lista = leerLista(texto);
    return { clave, etiqueta, valor: lista.join(", "), lista };
  }
  if (typeof formato === "object") {
    return { clave, etiqueta, valor: formato.codigos[texto.trim().toUpperCase()] ?? texto };
  }
  return { clave, etiqueta, valor: texto };
}

/**
 * Campos de `detalle` con nombres legibles (design D5): los de la tabla en su orden y después los desconocidos, con la
 * clave separada en palabras y el valor tal cual. Un valor `null` o vacío no se muestra. La vista nunca oculta lo que
 * S6 decidió mostrar ni muestra algo que S6 no envió.
 */
export function camposDetalle(detalle: EventoLineaTiempoDto["detalle"] | null | undefined): CampoDetalle[] {
  if (!detalle) {
    return [];
  }
  const presentes = Object.entries(detalle).filter(
    (entrada): entrada is [string, string] => typeof entrada[1] === "string" && entrada[1].trim() !== ""
  );
  const claves = new Set(presentes.map(([clave]) => clave));
  const campos: CampoDetalle[] = [];

  // El monto va primero y lleva su moneda; la moneda sola solo se muestra si no acompaña a ningún monto.
  const monto = montoDetalle(detalle, "monto");
  if (monto) {
    campos.push({ clave: "monto", etiqueta: "Monto", valor: monto });
  }
  const noDesembolsado = montoDetalle(detalle, "montoNoDesembolsado");
  if (noDesembolsado) {
    campos.push({ clave: "montoNoDesembolsado", etiqueta: "Monto no desembolsado", valor: noDesembolsado });
  }
  const consumidas = new Set<string>();
  if (monto) consumidas.add("monto");
  if (noDesembolsado) consumidas.add("montoNoDesembolsado");
  if (monto || noDesembolsado) consumidas.add("moneda");
  // Periodo y código de periodo son el mismo dato: se muestra uno solo.
  if (claves.has("periodo") && claves.has("codigoPeriodo") && detalle.periodo === detalle.codigoPeriodo) {
    consumidas.add("codigoPeriodo");
  }

  const resto = presentes
    .filter(([clave]) => !consumidas.has(clave))
    .sort(([a], [b]) => (POSICION.get(a) ?? Number.MAX_SAFE_INTEGER) - (POSICION.get(b) ?? Number.MAX_SAFE_INTEGER));

  for (const [clave, texto] of resto) {
    campos.push(formatear(clave, texto, DEFINICIONES.get(clave)?.formato ?? "texto"));
  }
  return campos;
}
