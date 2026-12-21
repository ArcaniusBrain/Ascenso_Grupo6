import Link from "next/link";
import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";
import { formatearFechaCorta, formatearFechaHora } from "@/lib/formato";
import { nombreAccesibleFila, textoFila } from "@/lib/linea-tiempo/presentacion";

/**
 * Una fila de la línea de tiempo (Figma «Fila/Actividad», nodo 26:772): el texto del evento a la izquierda y la fecha
 * a la derecha; por debajo de `md` la fecha pasa debajo del texto. Toda la fila es un enlace al detalle del evento y
 * es de solo lectura (HU-28.1 FA-5).
 */
export function FilaEvento({
  evento,
  href,
  conHora = false,
}: {
  evento: EventoLineaTiempoDto;
  href: string;
  conHora?: boolean;
}) {
  return (
    <Link
      href={href}
      aria-label={nombreAccesibleFila(evento)}
      className="ascenso-focus group flex flex-col gap-1 rounded-[var(--radius-sm)] py-2 md:flex-row md:items-start md:gap-3"
    >
      <span className="min-w-0 flex-1 text-cuerpo text-[var(--color-text-primary)] group-hover:text-[var(--color-text-brand)] group-hover:underline">
        {textoFila(evento)}
      </span>
      <time
        dateTime={evento.ocurridoEn}
        className="shrink-0 text-pequeno whitespace-nowrap text-[var(--color-text-muted)] md:text-right"
      >
        {conHora ? formatearFechaHora(evento.ocurridoEn) : formatearFechaCorta(evento.ocurridoEn)}
      </time>
    </Link>
  );
}
