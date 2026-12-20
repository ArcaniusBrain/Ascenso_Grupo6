import { FilasEsqueleto } from "@/components/linea-tiempo/ListaEventos";

/** Mientras se lee el detalle del evento: filas esqueleto, sin texto inventado (design D6). */
export default function CargandoEvento() {
  return (
    <main className="mx-auto w-full max-w-pagina px-6 py-12 lg:px-16">
      <div className="flex flex-col gap-6">
        <div className="h-9 w-64 animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
        <FilasEsqueleto cantidad={5} />
      </div>
    </main>
  );
}
