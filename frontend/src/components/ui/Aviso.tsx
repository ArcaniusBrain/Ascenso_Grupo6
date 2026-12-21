import { AlertCircle, CheckCircle2, Info, TriangleAlert } from "lucide-react";
import type { ReactNode } from "react";

export type TonoAviso = "info" | "alerta" | "peligro" | "exito";

/**
 * Aviso dentro del contenido, con el estilo del componente «Aviso» de Figma (nodo 22:61): fondo suave del tono, sin
 * borde, icono del color del tono y texto oscuro. «Info» usa el turquesa suave de Figma.
 */
const ESTILOS_AVISO: Record<TonoAviso, { contenedor: string; icono: string; Icono: typeof Info }> = {
  info: { contenedor: "bg-[var(--color-bg-accent-soft)]", icono: "text-[var(--color-icon-accent)]", Icono: Info },
  alerta: { contenedor: "bg-[var(--color-bg-warning-soft)]", icono: "text-[var(--color-icon-warning)]", Icono: TriangleAlert },
  peligro: { contenedor: "bg-[var(--color-bg-danger-soft)]", icono: "text-[var(--color-icon-danger)]", Icono: AlertCircle },
  exito: { contenedor: "bg-[var(--color-bg-success-soft)]", icono: "text-[var(--color-icon-success)]", Icono: CheckCircle2 },
};

export function Aviso({
  tono = "info",
  titulo,
  children,
  className = "",
}: {
  tono?: TonoAviso;
  titulo?: string;
  children: ReactNode;
  className?: string;
}) {
  const { contenedor, icono, Icono } = ESTILOS_AVISO[tono];

  return (
    <div
      role={tono === "peligro" || tono === "alerta" ? "alert" : "status"}
      className={`flex items-start gap-3 rounded-[var(--radius-md)] px-4 py-3 text-cuerpo leading-[1.375rem] text-[var(--color-text-primary)] ${contenedor} ${className}`}
    >
      <Icono className={`mt-0.5 size-5 shrink-0 ${icono}`} aria-hidden="true" />
      <div className="min-w-0 flex-1">
        {titulo ? (
          <>
            <p className="font-semibold">{titulo}</p>
            <div className="text-[var(--color-text-secondary)]">{children}</div>
          </>
        ) : (
          <div className="font-semibold">{children}</div>
        )}
      </div>
    </div>
  );
}
