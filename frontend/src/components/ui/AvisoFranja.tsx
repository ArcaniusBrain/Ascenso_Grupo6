import type { ReactNode } from "react";
import { AlertCircle, AlertTriangle, CheckCircle2, Clock } from "lucide-react";

export type TonoAvisoFranja = "info" | "alerta" | "exito" | "peligro";

const ESTILOS: Record<TonoAvisoFranja, { fondo: string; icono: string; Icono: typeof Clock }> = {
  info: { fondo: "bg-[var(--color-bg-accent-soft)]", icono: "text-[var(--color-icon-accent)]", Icono: Clock },
  alerta: { fondo: "bg-[var(--color-bg-warning-soft)]", icono: "text-[var(--color-icon-warning)]", Icono: AlertTriangle },
  exito: { fondo: "bg-[var(--color-bg-success-soft)]", icono: "text-[var(--color-icon-success)]", Icono: CheckCircle2 },
  peligro: { fondo: "bg-[var(--color-bg-danger-soft)]", icono: "text-[var(--color-icon-danger)]", Icono: AlertCircle },
};

/**
 * Franja de aviso a todo el ancho, entre la franja de estado y el contenido (Figma «Aviso», nodo 22:61, tonos Info,
 * Alerta y Éxito). Lleva, si aplica, la única acción primaria de la vista. `detalle` va bajo el texto (por ejemplo, los
 * datos de una suspensión en columnas, Figma 21).
 */
export function AvisoFranja({
  texto,
  accion,
  icono,
  tono = "info",
  detalle,
}: {
  texto: ReactNode;
  accion?: ReactNode;
  icono?: ReactNode;
  tono?: TonoAvisoFranja;
  detalle?: ReactNode;
}) {
  const estilo = ESTILOS[tono];
  return (
    <div
      className={`w-full ${estilo.fondo} px-6 lg:px-16 ${detalle ? "py-6" : "py-4"}`}
      role={tono === "alerta" || tono === "peligro" ? "alert" : "status"}
    >
      <div className={`mx-auto flex max-w-contenido flex-col gap-4 sm:flex-row ${detalle ? "sm:items-start" : "sm:items-center"}`}>
        <span className={`hidden shrink-0 sm:inline-flex ${detalle ? "pt-0.5" : ""} ${estilo.icono}`} aria-hidden="true">
          {icono ?? <estilo.Icono className="size-5" />}
        </span>
        <div className="flex flex-1 flex-col gap-3">
          <p
            className={
              detalle
                ? "font-display text-h3 font-semibold text-[var(--color-text-primary)]"
                : "text-cuerpo font-semibold text-[var(--color-text-primary)]"
            }
          >
            {texto}
          </p>
          {detalle}
        </div>
        {accion ? <div className="shrink-0 sm:self-center">{accion}</div> : null}
      </div>
    </div>
  );
}
