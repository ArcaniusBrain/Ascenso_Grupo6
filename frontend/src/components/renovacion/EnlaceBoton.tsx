import Link from "next/link";
import type { ReactNode } from "react";

const ESTILOS = {
  primario:
    "rounded-[var(--radius-md)] bg-[var(--color-bg-brand)] px-4 text-[var(--color-text-on-brand)] hover:bg-[var(--color-bg-brand-hover)]",
  secundario:
    "rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] px-4 text-[var(--color-text-primary)] hover:bg-[var(--color-bg-subtle)]",
  secundarioSobreColor:
    "rounded-[var(--radius-full)] border border-[var(--color-icon-on-brand)] bg-transparent px-5 text-[var(--color-text-on-brand)] hover:bg-white/10",
  terciario: "text-etiqueta text-[var(--color-text-brand)] hover:underline",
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
  const alto = variante === "terciario" ? "" : "h-11 text-cuerpo";
  return (
    <Link
      href={href}
      className={`ascenso-focus inline-flex items-center justify-center gap-2 font-semibold whitespace-nowrap transition-colors ${alto} ${ESTILOS[variante]}`}
    >
      {children}
    </Link>
  );
}
