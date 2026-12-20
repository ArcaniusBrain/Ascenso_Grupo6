import type { ReactNode } from "react";
import { Clock } from "lucide-react";

/**
 * Franja de aviso a todo el ancho, entre la franja de estado y el contenido (Figma «Aviso», nodo 22:61). Lleva la única
 * acción primaria de la vista.
 */
export function AvisoFranja({ texto, accion, icono }: { texto: ReactNode; accion?: ReactNode; icono?: ReactNode }) {
  return (
    <div className="w-full bg-[var(--color-bg-accent-soft)] px-6 py-4 lg:px-16">
      <div className="mx-auto flex max-w-contenido flex-col gap-4 sm:flex-row sm:items-center">
        <span className="hidden shrink-0 text-[var(--color-icon-accent)] sm:inline-flex" aria-hidden="true">
          {icono ?? <Clock className="size-5" />}
        </span>
        <p className="flex-1 text-cuerpo font-semibold text-[var(--color-text-primary)]">{texto}</p>
        {accion ? <div className="shrink-0">{accion}</div> : null}
      </div>
    </div>
  );
}
