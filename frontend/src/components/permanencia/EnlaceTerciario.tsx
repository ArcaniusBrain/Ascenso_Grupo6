import Link from "next/link";
import type { ReactNode } from "react";

/**
 * Enlace de navegación con el aspecto del botón terciario de `Boton` (Figma 24 y 25: «Evaluar», «Aplicar consecuencia» y
 * «Volver a Permanencia»). Navega con `Link`; las clases son las de `Boton variante="terciario"`.
 */
export function EnlaceTerciario({ href, children, className = "" }: { href: string; children: ReactNode; className?: string }) {
  return (
    <Link
      href={href}
      className={`ascenso-focus inline-flex h-11 items-center justify-center gap-2 whitespace-nowrap rounded-[var(--radius-md)] bg-transparent px-4 text-cuerpo font-semibold leading-[1.25rem] text-[var(--color-text-brand)] transition-colors hover:bg-[var(--color-bg-brand-soft)] ${className}`}
    >
      {children}
    </Link>
  );
}
