"use client";

import { useId } from "react";

/** Dos opciones excluyentes sin valor por defecto (Aprobar/Rechazar, Favorable/No favorable): design D3. */
export function OpcionesDecision({
  leyenda,
  opciones,
  valor,
  onCambiar,
  deshabilitado = false,
}: {
  leyenda: string;
  opciones: readonly { valor: string; etiqueta: string }[];
  valor: string;
  onCambiar: (valor: string) => void;
  deshabilitado?: boolean;
}) {
  const nombre = useId();
  return (
    <fieldset className="flex flex-col gap-2" disabled={deshabilitado}>
      <legend className="pb-2 text-etiqueta font-medium text-[var(--color-text-secondary)]">{leyenda}</legend>
      <div className="flex flex-col gap-3 sm:flex-row">
        {opciones.map((op) => (
          <label
            key={op.valor}
            className={`flex flex-1 cursor-pointer items-center gap-2 rounded-[var(--radius-md)] border px-4 py-3 text-cuerpo ${
              valor === op.valor ? "border-2 border-[var(--color-border-brand)]" : "border-[var(--color-border-strong)]"
            }`}
          >
            <input
              type="radio"
              name={nombre}
              value={op.valor}
              checked={valor === op.valor}
              onChange={() => onCambiar(op.valor)}
            />
            {op.etiqueta}
          </label>
        ))}
      </div>
    </fieldset>
  );
}
