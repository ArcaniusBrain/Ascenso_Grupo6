import Link from "next/link";
import { MarcaLogo } from "@/components/ui/Marca";

/**
 * Página no encontrada. También la ve quien abre una beca que no es suya: S4 responde 404 en ambos casos y no se
 * revela cuál de los dos es (design §5 de `preparar-base-frontend-becas`).
 */
export default function NoEncontrada() {
  return (
    <main className="flex min-h-screen flex-col bg-[var(--color-bg-surface)]">
      <div className="w-full bg-[var(--color-bg-brand-strong)] px-6 py-6 lg:px-16">
        <div className="mx-auto max-w-contenido">
          <Link href="/inicio" className="ascenso-focus inline-flex rounded-[var(--radius-sm)]">
            <MarcaLogo variante="oscuro" />
          </Link>
        </div>
      </div>
      <div className="mx-auto flex w-full max-w-contenido flex-col gap-6 px-6 py-16 lg:px-16">
        <h1 className="font-display text-h1 font-bold text-[var(--color-text-primary)] md:text-display">
          No encontramos esta página
        </h1>
        <p className="max-w-[40rem] text-cuerpo text-[var(--color-text-secondary)]">
          La dirección no existe o no tienes acceso a lo que buscas. Si llegaste desde un enlace, revisa que esté completo.
        </p>
        <Link
          href="/inicio"
          className="ascenso-focus inline-flex h-11 w-fit items-center rounded-[var(--radius-md)] bg-[var(--color-bg-brand)] px-5 text-cuerpo font-semibold text-[var(--color-text-on-brand)] hover:bg-[var(--color-bg-brand-hover)]"
        >
          Ir al inicio
        </Link>
      </div>
    </main>
  );
}
