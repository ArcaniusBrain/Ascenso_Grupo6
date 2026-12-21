import Link from "next/link";
import type { ReactNode } from "react";

/** Las mismas clases de `Boton` por variante (sin los estados `disabled`, que un enlace no tiene). */
const ESTILOS = {
  primario:
    "rounded-[var(--radius-md)] bg-[var(--color-bg-brand)] text-[var(--color-text-on-brand)] hover:bg-[var(--color-bg-brand-hover)]",
  secundario:
    "rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] text-[var(--color-text-primary)] hover:bg-[var(--color-bg-subtle)]",
  terciario:
    "rounded-[var(--radius-md)] bg-transparent text-[var(--color-text-brand)] hover:bg-[var(--color-bg-brand-soft)]",
  secundarioSobreColor:
    "rounded-[var(--radius-full)] border border-[var(--color-icon-on-brand)] bg-transparent px-5 text-[var(--color-text-on-brand)] hover:bg-white/10",
} as const;

/** Enlace con el aspecto de `Boton` (navegar no es una acción: no usa `<button>`). */
export function EnlaceBoton({
  href,
  variante = "secundario",
  children,
}: {
  href: string;
  variante?: keyof typeof ESTILOS;
  children: ReactNode;
}) {
  return (
    <Link
      href={href}
      className={`ascenso-focus inline-flex h-11 items-center justify-center gap-2 px-4 text-cuerpo font-semibold leading-[1.25rem] whitespace-nowrap transition-colors ${ESTILOS[variante]}`}
    >
      {children}
    </Link>
  );
}
