import { calcularPeldanos, type DesembolsoEscalera, type EstadoPeldano } from "@/lib/ui/escalera";

const PELDANO: Record<EstadoPeldano, string> = {
  pagado: "bg-[var(--color-bg-surface)]",
  programado: "bg-[var(--color-bg-success)]",
  incidencia: "bg-[var(--color-bg-warning-soft)]",
};

/**
 * Escalera de desembolsos de la franja de «Mi beca» (Figma 09, nodo 26:710): un peldaño por desembolso, más alto a
 * medida que avanza. En pantallas angostas se muestra como lista, porque los peldaños no caben uno al lado del otro.
 */
export function EscaleraDesembolsos({ desembolsos }: { desembolsos: readonly DesembolsoEscalera[] }) {
  const peldanos = calcularPeldanos(desembolsos);
  if (peldanos.length === 0) {
    return null;
  }

  return (
    <>
      <ol className="hidden items-end md:flex" aria-label="Desembolsos">
        {peldanos.map((p) => (
          <li key={p.id} className="flex min-w-0 flex-1 flex-col gap-3" style={{ height: `${p.alturaRem}rem` }}>
            <div className="px-4">
              <p
                className={
                  p.estado === "pagado"
                    ? "font-display text-h3 font-semibold text-[var(--color-text-on-brand)]"
                    : "text-cuerpo text-[var(--color-text-on-brand-muted)]"
                }
              >
                {p.etiqueta}
              </p>
              <p className="text-pequeno text-[var(--color-text-on-brand-muted)]">{p.detalle}</p>
            </div>
            <div aria-hidden="true" className={`min-h-0 w-full flex-1 ${PELDANO[p.estado]}`} />
          </li>
        ))}
      </ol>
      <ol className="flex flex-col gap-2 pb-6 md:hidden" aria-label="Desembolsos">
        {peldanos.map((p) => (
          <li key={p.id} className="flex items-center justify-between gap-4 border-b border-white/15 py-2 last:border-b-0">
            <span className="text-cuerpo font-semibold text-[var(--color-text-on-brand)]">{p.etiqueta}</span>
            <span className="text-pequeno text-[var(--color-text-on-brand-muted)]">{p.detalle}</span>
          </li>
        ))}
      </ol>
    </>
  );
}
