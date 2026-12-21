/** Esqueleto de una superficie mientras llegan los datos del servicio (estado «cargando»). */
export function EsqueletoSeccion({ titulo, filas = 3 }: { titulo: string; filas?: number }) {
  return (
    <section className="flex flex-col" aria-busy="true" aria-label={`${titulo}: cargando`}>
      <div className="border-b-2 border-[var(--color-border-strong)] pb-4">
        <div className="h-9 w-64 max-w-full animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
      </div>
      {Array.from({ length: filas }, (_, i) => (
        <div key={i} className="flex justify-between gap-4 border-b border-[var(--color-border-default)] py-4">
          <div className="h-5 w-32 animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
          <div className="h-5 w-40 animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
        </div>
      ))}
    </section>
  );
}
