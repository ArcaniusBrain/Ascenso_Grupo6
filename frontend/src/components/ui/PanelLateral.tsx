"use client";

import { useEffect, useId, type ReactNode } from "react";
import { X } from "lucide-react";

/**
 * Panel lateral de las acciones con formulario (molde de Figma 10, nodo 29:788): velo sobre la vista, panel de 35 rem a
 * la derecha y pantalla completa por debajo de `md`. Decisión de Sebas (20-dic-2026): toda acción con formulario usa
 * este panel; el `Modal` centrado queda para confirmaciones cortas.
 */
export function PanelLateral({
  abierto,
  onCerrar,
  titulo,
  antetitulo,
  descripcion,
  children,
  pie,
  bloquearCierre = false,
}: {
  abierto: boolean;
  onCerrar: () => void;
  titulo: string;
  /** Texto pequeño sobre el título, por ejemplo «Paso 2 de 2». */
  antetitulo?: string;
  /** Línea bajo el título, por ejemplo «María Rodríguez · periodo 2026-2» (Figma 12). */
  descripcion?: ReactNode;
  children: ReactNode;
  /** Botones de la acción (Cancelar y el único primario) y notas finales. */
  pie?: ReactNode;
  /** Mientras se envía, no se cierra con Escape ni con la X. */
  bloquearCierre?: boolean;
}) {
  const tituloId = useId();

  useEffect(() => {
    if (!abierto) {
      return;
    }
    function cerrarConEscape(e: KeyboardEvent) {
      if (e.key === "Escape" && !bloquearCierre) {
        onCerrar();
      }
    }
    window.addEventListener("keydown", cerrarConEscape);
    return () => window.removeEventListener("keydown", cerrarConEscape);
  }, [abierto, onCerrar, bloquearCierre]);

  if (!abierto) {
    return null;
  }

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-[var(--color-bg-brand-strong)]/60" role="presentation">
      <section
        role="dialog"
        aria-modal="true"
        aria-labelledby={tituloId}
        className="flex h-full w-full flex-col gap-8 overflow-y-auto bg-[var(--color-bg-surface)] px-6 py-10 shadow-[0_0.0625rem_0.125rem_#0e21400f,0_0.75rem_2rem_#0e21401f] md:max-w-[35rem] md:px-16 md:py-12"
      >
        <header className="flex items-start gap-4">
          <div className="flex flex-1 flex-col gap-2">
            {antetitulo ? (
              <p className="text-pequeno font-semibold tracking-wide text-[var(--color-text-muted)] uppercase">{antetitulo}</p>
            ) : null}
            <h2 id={tituloId} className="font-display text-h1 font-bold md:text-display">
              {titulo}
            </h2>
            {descripcion ? <p className="text-cuerpo text-[var(--color-text-secondary)]">{descripcion}</p> : null}
          </div>
          <button
            type="button"
            onClick={onCerrar}
            disabled={bloquearCierre}
            aria-label="Cerrar"
            className="ascenso-focus inline-flex size-9 shrink-0 cursor-pointer items-center justify-center rounded-[var(--radius-sm)] text-[var(--color-text-secondary)] hover:bg-[var(--color-bg-subtle)] disabled:cursor-not-allowed"
          >
            <X className="size-6" aria-hidden="true" />
          </button>
        </header>
        {children}
        {pie}
      </section>
    </div>
  );
}
