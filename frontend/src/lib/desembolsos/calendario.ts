import { formatearFechaCorta, formatearMoneda } from "@/lib/formato";
import { desdeCalendario, estadoPeldano, presentacionEstado } from "@/lib/desembolsos/estados";
import type { DesembolsoEscalera } from "@/lib/ui/escalera";
import type {
  CalendarioDesembolsosDto,
  DefinirCalendarioRequest,
  DesembolsoCalendarioDto,
  TramoCalendarioDto,
} from "@/lib/contratos/s4-desembolsos";

/**
 * Un desembolso queda fijo (no se edita ni se envía) si ya no está Programado, o si está Programado con un pago
 * registrado pendiente de confirmar (HU-19.1; D5 y D8). El backend conserva los fijos al guardar.
 */
export function esFijo(d: Pick<DesembolsoCalendarioDto, "estado" | "pagos">): boolean {
  return d.estado !== "Programado" || (d.pagos ?? []).some((p) => p.estado === "Registrado");
}

/**
 * Qué ve Finanzas bajo la lista de desembolsos (HU-19.1; D4): el editor si S4 permite definir el calendario, el motivo
 * de S4 tal cual si no lo permite (por ejemplo E3, beca no *Activa*, o E10, programa sin monto ni modalidad), o nada
 * para los demás roles.
 */
export type VistaEditorCalendario = { tipo: "editor" } | { tipo: "motivo"; motivo: string } | { tipo: "nada" };

export function vistaEditorCalendario(
  calendario: Pick<CalendarioDesembolsosDto, "puedeEditar" | "motivoNoEditable">,
  esFinanzas: boolean,
  hayPeriodo: boolean
): VistaEditorCalendario {
  if (!esFinanzas || !hayPeriodo) {
    return { tipo: "nada" };
  }
  if (calendario.puedeEditar) {
    return { tipo: "editor" };
  }
  return calendario.motivoNoEditable ? { tipo: "motivo", motivo: calendario.motivoNoEditable } : { tipo: "nada" };
}

/** Desembolsos de un periodo, por fecha. */
export function desembolsosDelPeriodo(calendario: CalendarioDesembolsosDto, periodo: string): DesembolsoCalendarioDto[] {
  return calendario.desembolsos
    .filter((d) => d.codigoPeriodo === periodo)
    .sort((a, b) => a.fechaPrevista.localeCompare(b.fechaPrevista));
}

/** Periodos con desembolsos o con tramo aprobado, en orden. */
export function periodosDelCalendario(calendario: CalendarioDesembolsosDto): string[] {
  const todos = new Set([...calendario.tramos.map((t) => t.codigoPeriodo), ...calendario.desembolsos.map((d) => d.codigoPeriodo)]);
  return [...todos].sort();
}

/**
 * Periodo que se abre primero: el actual si la beca lo tiene; si no, el primero con un desembolso por pagar; si no,
 * el último con desembolsos; y si no hay ninguno, el primer tramo.
 */
export function periodoInicial(calendario: CalendarioDesembolsosDto, periodoActual: string | null): string | null {
  const periodos = periodosDelCalendario(calendario);
  if (periodoActual && periodos.includes(periodoActual)) {
    return periodoActual;
  }
  const porPagar = calendario.desembolsos
    .filter((d) => d.estado === "Programado" || d.estado === "Aplazado")
    .map((d) => d.codigoPeriodo)
    .sort()[0];
  if (porPagar) {
    return porPagar;
  }
  const conDesembolsos = [...new Set(calendario.desembolsos.map((d) => d.codigoPeriodo))].sort();
  return conDesembolsos[conDesembolsos.length - 1] ?? periodos[0] ?? null;
}

export function tramoDelPeriodo(calendario: CalendarioDesembolsosDto, periodo: string): TramoCalendarioDto | null {
  return calendario.tramos.find((t) => t.codigoPeriodo === periodo) ?? null;
}

/** Fila editable del editor; los montos se escriben como texto y se convierten al guardar. */
export interface FilaEditable {
  clave: string;
  fechaPrevista: string;
  monto: string;
}

export interface EstadoEditor {
  periodo: string;
  version: number;
  filas: FilaEditable[];
  /** Mensaje del sistema tras guardar o al recargar por un conflicto (HU-19.1 Escenario 12). */
  aviso: string | null;
}

let secuencia = 0;
export function nuevaClave(): string {
  secuencia += 1;
  return `fila-${secuencia}`;
}

/** Abre el editor de un periodo con sus desembolsos editables (los fijos se muestran aparte, sin edición). */
export function abrirEditor(calendario: CalendarioDesembolsosDto, periodo: string): EstadoEditor {
  const filas = desembolsosDelPeriodo(calendario, periodo)
    .filter((d) => !esFijo(d))
    .map((d) => ({ clave: d.id, fechaPrevista: d.fechaPrevista, monto: String(d.monto) }));
  return { periodo, version: calendario.version, filas, aviso: null };
}

/**
 * Tras un `409` (otra persona guardó antes), se presenta el calendario vigente y se conserva lo escrito para que la
 * persona reintente con la versión nueva (HU-19.1 Escenario 12; D5).
 */
export function trasConflicto(editor: EstadoEditor, vigente: CalendarioDesembolsosDto, mensaje: string): EstadoEditor {
  return { ...editor, version: vigente.version, aviso: mensaje };
}

function aNumero(texto: string): number {
  return Number(texto.trim().replace(/\s/g, "").replace(",", "."));
}

/** Total del periodo que calcula la vista: los fijos sin cancelados más las filas escritas. Solo informativo (D5). */
export function totalInformativo(calendario: CalendarioDesembolsosDto, editor: EstadoEditor): number {
  const fijos = desembolsosDelPeriodo(calendario, editor.periodo)
    .filter((d) => esFijo(d) && d.estado !== "Cancelado")
    .reduce((s, d) => s + d.monto, 0);
  const escritos = editor.filas.reduce((s, f) => {
    const n = aNumero(f.monto);
    return Number.isFinite(n) ? s + n : s;
  }, 0);
  return fijos + escritos;
}

export const MENSAJE_FILAS_INCOMPLETAS = "Completa la fecha y un monto mayor que cero en cada desembolso.";
export const MENSAJE_SIN_FILAS = "Agrega al menos un desembolso.";

/**
 * Cuerpo del `PUT` con `versionEsperada`: solo las filas editables (los fijos los conserva el backend). Devuelve el
 * error de interfaz si falta un dato; las reglas (tope, estado de la beca) las decide el backend.
 */
export function crearCuerpoCalendario(
  editor: EstadoEditor,
  moneda: string
): { ok: true; cuerpo: DefinirCalendarioRequest } | { ok: false; error: string } {
  if (editor.filas.length === 0) {
    return { ok: false, error: MENSAJE_SIN_FILAS };
  }
  const desembolsos = editor.filas.map((f) => ({ fechaPrevista: f.fechaPrevista.trim(), monto: aNumero(f.monto), moneda }));
  if (desembolsos.some((d) => !/^\d{4}-\d{2}-\d{2}$/.test(d.fechaPrevista) || !Number.isFinite(d.monto) || d.monto <= 0)) {
    return { ok: false, error: MENSAJE_FILAS_INCOMPLETAS };
  }
  return { ok: true, cuerpo: { codigoPeriodo: editor.periodo, versionEsperada: editor.version, desembolsos } };
}

/**
 * Peldaños de la escalera de la franja (Figma 09): los desembolsos del periodo inicial sin los cancelados, con la
 * fecha como etiqueta y «$ 500, pagado» como detalle. Un fallido o devuelto se lee como no pagado (HU-20.2 E1).
 */
export function desembolsosEscalera(
  calendario: CalendarioDesembolsosDto,
  periodoActual: string | null
): DesembolsoEscalera[] {
  const periodo = periodoInicial(calendario, periodoActual);
  if (!periodo) {
    return [];
  }
  return desembolsosDelPeriodo(calendario, periodo).flatMap((d) => {
    const estado = estadoPeldano(d.estado);
    if (!estado) {
      return [];
    }
    const vista = desdeCalendario(d, calendario.becaId, "");
    return [
      {
        id: d.id,
        fecha: d.fechaPrevista,
        etiqueta: formatearFechaCorta(d.fechaPrevista),
        detalle: `${formatearMoneda(d.monto, d.moneda)}, ${presentacionEstado(vista).texto.toLowerCase()}`,
        estado,
      },
    ];
  });
}
