"use client";

import { useId } from "react";

/**
 * Dos opciones excluyentes sin valor por defecto (Aprobar/Rechazar, Favorable/No favorable): design D3 y Figma
 * `Bloque/Opción de decisión` (78:872). Cada opción es una tarjeta seleccionable a partes iguales; la elegida lleva el
 * borde de 2 en `color/border/brand` y su círculo relleno de borde ancho. El radio nativo se conserva para el teclado y
 * los lectores de pantalla.
 */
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
        {opciones.map((op) => {
          const seleccionada = valor === op.valor;
          return (
            <label
              key={op.valor}
              className={`flex flex-1 cursor-pointer items-center gap-2 rounded-[var(--radius-md)] bg-[var(--color-bg-surface)] px-4 py-3 text-cuerpo text-[var(--color-text-primary)] has-[:disabled]:cursor-not-allowed ${
                seleccionada
                  ? "border-2 border-[var(--color-border-brand)]"
                  : "border border-[var(--color-border-strong)] hover:bg-[var(--color-bg-subtle)]"
              }`}
            >
              <input
                type="radio"
                name={nombre}
                value={op.valor}
                checked={seleccionada}
                onChange={() => onCambiar(op.valor)}
                className="ascenso-focus size-4 shrink-0 cursor-pointer appearance-none rounded-full border-[1.5px] border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] checked:border-[0.3125rem] checked:border-[var(--color-border-brand)] disabled:cursor-not-allowed"
              />
              {op.etiqueta}
            </label>
          );
        })}
      </div>
    </fieldset>
  );
}
