"use client";

import { useEffect, useId, type ReactNode } from "react";
import { X } from "lucide-react";

/**
 * Panel lateral con el patrón de Figma 10 (nodo 29:629): a la derecha desde `md` y a pantalla completa por debajo,
 * título, contenido y los botones Cancelar y de acción al pie. Escape lo cierra salvo mientras se envía.
 */
export function PanelLateral({
  abierto,
  onCerrar,
  titulo,
  ocupado = false,
  pie,
  children,
}: {
  abierto: boolean;
  onCerrar: () => void;
  titulo: string;
  ocupado?: boolean;
  pie: ReactNode;
  children: ReactNode;
}) {
  const tituloId = useId();

  useEffect(() => {
    if (!abierto) {
      return;
    }
    function cerrarConEscape(e: KeyboardEvent) {
      if (e.key === "Escape" && !ocupado) {
        onCerrar();
      }
    }
    window.addEventListener("keydown", cerrarConEscape);
    return () => window.removeEventListener("keydown", cerrarConEscape);
  }, [abierto, onCerrar, ocupado]);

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
          <h2 id={tituloId} className="flex-1 font-display text-h1 font-bold">
            {titulo}
          </h2>
          <button
            type="button"
            onClick={onCerrar}
            disabled={ocupado}
            aria-label="Cerrar"
            className="ascenso-focus inline-flex size-9 shrink-0 cursor-pointer items-center justify-center rounded-[var(--radius-sm)] text-[var(--color-text-secondary)] hover:bg-[var(--color-bg-subtle)]"
          >
            <X className="size-6" aria-hidden="true" />
          </button>
        </header>
        <div className="flex flex-col gap-6">{children}</div>
        <div className="mt-auto flex flex-col-reverse gap-3 sm:flex-row">{pie}</div>
      </section>
    </div>
  );
}
