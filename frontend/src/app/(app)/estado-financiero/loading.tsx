/** Esqueleto de la franja mientras el servidor consulta las cifras del programa (design, vista «Estado financiero»). */
export default function CargandoEstadoFinanciero() {
  return (
    <div className="flex min-h-screen flex-col bg-[var(--color-bg-surface)]" aria-busy="true">
      <div className="w-full bg-[var(--color-bg-accent-strong)] px-6 pt-6 lg:px-16">
        <div className="mx-auto flex max-w-contenido animate-pulse flex-col gap-6 pb-12">
          <div className="h-10 w-full rounded-[var(--radius-md)] bg-white/10" />
          <div className="mt-8 flex flex-col gap-6 lg:flex-row lg:items-end lg:justify-between">
            <div className="h-12 w-3/4 max-w-[30rem] rounded-[var(--radius-md)] bg-white/15" />
            {/* Selector «Programa» a la derecha del título (Figma 16). */}
            <div className="h-[4.5rem] w-full rounded-[var(--radius-md)] bg-white/10 lg:w-80" />
          </div>
          <div className="flex flex-col gap-4 lg:flex-row">
            <div className="h-16 w-48 rounded-[var(--radius-md)] bg-white/10" />
            <div className="h-16 w-48 rounded-[var(--radius-md)] bg-white/10" />
            <div className="h-16 w-48 rounded-[var(--radius-md)] bg-white/10" />
            <div className="h-16 w-56 rounded-[var(--radius-md)] bg-white/15" />
          </div>
        </div>
      </div>
      <p className="sr-only" role="status">
        Consultando el estado financiero…
      </p>
    </div>
  );
}
