"use client";

import { useState } from "react";
import { Plus, Trash2 } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { ErrorApiAscenso, llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import {
  abrirEditor,
  crearCuerpoCalendario,
  nuevaClave,
  totalInformativo,
  trasConflicto,
  type EstadoEditor,
} from "@/lib/desembolsos/calendario";
import { formatearMoneda } from "@/lib/formato";
import type { CalendarioDesembolsosDto, TramoCalendarioDto } from "@/lib/contratos/s4-desembolsos";

/**
 * Editor del calendario de un periodo para Finanzas (HU-19.1; D5): filas editables de fecha y monto, total
 * informativo frente a lo aprobado y el único botón primario «Guardar calendario». Los desembolsos fijos se muestran
 * en la tabla de arriba y el backend los conserva. Con un `409` presenta el calendario vigente y conserva lo escrito.
 */
export function EditorCalendario({
  calendario,
  periodo,
  tramo,
  onCalendario,
}: {
  calendario: CalendarioDesembolsosDto;
  periodo: string;
  tramo: TramoCalendarioDto | null;
  onCalendario: (c: CalendarioDesembolsosDto) => void;
}) {
  const [editor, setEditor] = useState<EstadoEditor>(() => abrirEditor(calendario, periodo));
  const [error, setError] = useState<string | null>(null);
  const [exito, setExito] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const moneda = tramo?.moneda ?? "USD";
  const total = totalInformativo(calendario, editor);
  const ruta = `/api/v1/becas/${encodeURIComponent(calendario.becaId)}/calendario-desembolsos`;

  function cambiarFila(clave: string, cambio: Partial<{ fechaPrevista: string; monto: string }>) {
    setEditor((e) => ({ ...e, filas: e.filas.map((f) => (f.clave === clave ? { ...f, ...cambio } : f)) }));
  }

  async function guardar() {
    setExito(null);
    const r = crearCuerpoCalendario(editor, moneda);
    if (!r.ok) {
      setError(r.error);
      return;
    }
    setError(null);
    setGuardando(true);
    try {
      const nuevo = await llamarApiBff<CalendarioDesembolsosDto>(ruta, { method: "PUT", body: r.cuerpo });
      onCalendario(nuevo);
      setEditor(abrirEditor(nuevo, periodo));
      setExito("Calendario guardado.");
    } catch (e) {
      if (e instanceof ErrorApiAscenso && e.status === 409) {
        // HU-19.1 Escenario 12: aviso del sistema, calendario vigente y lo escrito para reintentar.
        try {
          const vigente = await llamarApiBff<CalendarioDesembolsosDto>(ruta);
          onCalendario(vigente);
          setEditor((actual) => trasConflicto(actual, vigente, e.message));
        } catch (recarga) {
          setError(mensajeDeError(recarga));
        }
      } else {
        setError(mensajeDeError(e));
      }
    } finally {
      setGuardando(false);
    }
  }

  return (
    <section aria-label={`Editar calendario ${periodo}`} className="flex flex-col gap-5">
      <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">Programar desembolsos de {periodo}</h3>
      {editor.aviso ? (
        <Aviso tono="alerta" titulo="El calendario cambió">
          {editor.aviso} Arriba ves el calendario vigente; lo que escribiste sigue aquí para que lo revises y guardes de nuevo.
        </Aviso>
      ) : null}
      {editor.filas.length === 0 ? (
        <p className="text-cuerpo text-[var(--color-text-secondary)]">No hay desembolsos por programar en este periodo. Agrega el primero.</p>
      ) : (
        <ul className="flex flex-col gap-3">
          {editor.filas.map((f, i) => (
            <li key={f.clave} className="grid grid-cols-1 items-end gap-3 sm:grid-cols-[1fr_1fr_auto]">
              <CampoFecha
                etiqueta={`Fecha ${i + 1}`}
                value={f.fechaPrevista}
                disabled={guardando}
                onChange={(e) => cambiarFila(f.clave, { fechaPrevista: e.target.value })}
              />
              <Campo
                etiqueta={`Monto ${i + 1}`}
                inputMode="decimal"
                value={f.monto}
                disabled={guardando}
                onChange={(e) => cambiarFila(f.clave, { monto: e.target.value })}
              />
              <Boton
                variante="terciario"
                aria-label={`Quitar el desembolso ${i + 1}`}
                icono={<Trash2 className="size-4" aria-hidden="true" />}
                disabled={guardando}
                onClick={() => setEditor((e) => ({ ...e, filas: e.filas.filter((x) => x.clave !== f.clave) }))}
              >
                Quitar
              </Boton>
            </li>
          ))}
        </ul>
      )}
      <div>
        <Boton
          variante="secundario"
          icono={<Plus className="size-4" aria-hidden="true" />}
          disabled={guardando}
          onClick={() => setEditor((e) => ({ ...e, filas: [...e.filas, { clave: nuevaClave(), fechaPrevista: "", monto: "" }] }))}
        >
          Agregar desembolso
        </Boton>
      </div>
      <p className="text-cuerpo text-[var(--color-text-secondary)]" aria-live="polite">
        Total del periodo con lo escrito: <strong className="text-[var(--color-text-primary)]">{formatearMoneda(total, moneda)}</strong>
        {tramo ? ` de ${formatearMoneda(tramo.montoAprobado, tramo.moneda)} aprobados.` : "."} El sistema lo verifica al guardar.
      </p>
      {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      {exito ? <Aviso tono="exito">{exito}</Aviso> : null}
      <div>
        <Boton cargando={guardando} onClick={guardar}>
          Guardar calendario
        </Boton>
      </div>
    </section>
  );
}
