import { FilasEsqueleto } from "@/components/linea-tiempo/ListaEventos";

/** Mientras se lee la línea de tiempo: filas esqueleto del mismo alto, sin texto inventado (design D6). */
export default function CargandoLineaTiempo() {
  return (
    <main className="mx-auto w-full max-w-pagina px-6 py-12 lg:px-16">
      <div className="flex flex-col gap-6">
        <div className="h-9 w-48 animate-pulse rounded-[var(--radius-sm)] bg-[var(--color-bg-subtle)]" />
        <FilasEsqueleto cantidad={8} />
      </div>
    </main>
  );
}
