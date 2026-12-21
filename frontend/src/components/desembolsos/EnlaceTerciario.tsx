import Link from "next/link";
import type { ReactNode } from "react";

/**
 * Enlace de navegación con el aspecto del botón terciario de `Boton` («Abrir beca», «Ver detalle» en Figma 10 y 15): las
 * mismas clases base y de la variante `terciario`, pero como `Link`, porque lleva a otra página.
 */
export function EnlaceTerciario({ href, children }: { href: string; children: ReactNode }) {
  return (
    <Link
      href={href}
      className="ascenso-focus inline-flex h-11 cursor-pointer items-center justify-center gap-2 rounded-[var(--radius-md)] bg-transparent px-4 text-cuerpo leading-[1.25rem] font-semibold text-[var(--color-text-brand)] transition-colors hover:bg-[var(--color-bg-brand-soft)]"
    >
      {children}
    </Link>
  );
}
