"use client";

import { useEffect, useId, type ReactNode } from "react";
import { X } from "lucide-react";

/**
 * Panel lateral de la pausa con el molde de Figma 10 (nodo 29:629): a la derecha desde `md` y a pantalla completa por
 * debajo. Se cierra con Escape o con la X, salvo mientras se envía.
 */
export function PanelLateral({
  abierto,
  onCerrar,
  titulo,
  ocupado = false,
  children,
}: {
  abierto: boolean;
  onCerrar: () => void;
  titulo: string;
  ocupado?: boolean;
  children: ReactNode;
}) {
  const tituloId = useId();

  useEffect(() => {
    if (!abierto) {
      return;
    }
    function manejarEscape(e: KeyboardEvent) {
      if (e.key === "Escape" && !ocupado) {
        onCerrar();
      }
    }
    window.addEventListener("keydown", manejarEscape);
    return () => window.removeEventListener("keydown", manejarEscape);
  }, [abierto, ocupado, onCerrar]);

  if (!abierto) {
    return null;
  }

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-[var(--color-bg-brand-strong)]/60" role="presentation">
      <section
        role="dialog"
        aria-modal="true"
        aria-labelledby={tituloId}
        className="flex h-full w-full flex-col gap-8 overflow-y-auto bg-[var(--color-bg-surface)] px-6 py-10 text-[var(--color-text-primary)] shadow-[0_0.0625rem_0.125rem_#0e21400f,0_0.75rem_2rem_#0e21401f] md:max-w-[35rem] md:px-16 md:py-12"
      >
        <header className="flex items-start gap-4">
          <h2 id={tituloId} className="flex-1 font-display text-h1 font-bold md:text-display">
            {titulo}
          </h2>
          <button
            type="button"
            onClick={onCerrar}
            disabled={ocupado}
            aria-label="Cerrar"
            className="ascenso-focus inline-flex size-9 shrink-0 cursor-pointer items-center justify-center rounded-[var(--radius-sm)] text-[var(--color-text-secondary)] hover:bg-[var(--color-bg-subtle)] disabled:cursor-not-allowed"
          >
            <X className="size-6" aria-hidden="true" />
          </button>
        </header>
        {children}
      </section>
    </div>
  );
}
