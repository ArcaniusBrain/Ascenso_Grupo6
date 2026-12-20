import { FilaEvento } from "@/components/linea-tiempo/FilaEvento";
import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";

/** Lista ordenada de eventos, en el orden en que llegan (la sección y la vista completa ya los dan cronológicos). */
export function ListaEventos({
  eventos,
  hrefEvento,
  conHora = false,
  inicio = 1,
}: {
  eventos: readonly EventoLineaTiempoDto[];
  hrefEvento: (evento: EventoLineaTiempoDto) => string;
  conHora?: boolean;
  /** Número del primer evento de la página, para que la lista numerada siga entre páginas. */
  inicio?: number;
}) {
  return (
    <ol start={inicio} className="flex flex-col">
      {eventos.map((evento) => (
        <li key={evento.eventoId}>
          <FilaEvento evento={evento} href={hrefEvento(evento)} conHora={conHora} />
        </li>
      ))}
    </ol>
  );
}

/** Filas esqueleto del mismo alto que las reales, mientras se lee la línea de tiempo (design D6). */
export function FilasEsqueleto({ cantidad }: { cantidad: number }) {
  return (
    <div aria-busy="true" aria-label="Cargando la línea de tiempo" className="flex flex-col">
      {Array.from({ length: cantidad }, (_, i) => (
        <div key={i} className="flex items-center gap-3 py-2">
          <span className="h-[1.375rem] flex-1 animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
          <span className="h-[1.125rem] w-20 animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
        </div>
      ))}
    </div>
  );
}
