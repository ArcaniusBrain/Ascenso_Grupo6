import type { ReactNode } from "react";
import Link from "next/link";

const BASE =
  "ascenso-focus inline-flex h-11 shrink-0 items-center justify-center gap-2 rounded-[var(--radius-md)] px-4 text-cuerpo font-semibold leading-[1.25rem] whitespace-nowrap transition-colors";

const VARIANTES = {
  secundario:
    "border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] text-[var(--color-text-primary)] hover:bg-[var(--color-bg-subtle)]",
  terciario: "bg-transparent text-[var(--color-text-brand)] hover:bg-[var(--color-bg-brand-soft)]",
} as const;

/**
 * Enlace de navegación con el aspecto de `Boton` (Figma 02 · Componentes): `secundario` para «Abrir» y «Ver beca» de las
 * filas (Figma 22 y 23) y `terciario` para «Volver a los becarios». Repite las clases de `Boton` porque la base no expone
 * un enlace con aspecto de botón.
 */
export function EnlaceBoton({
  href,
  variante,
  className = "",
  children,
}: {
  href: string;
  variante: keyof typeof VARIANTES;
  className?: string;
  children: ReactNode;
}) {
  return (
    <Link href={href} className={`${BASE} ${VARIANTES[variante]} ${className}`}>
      {children}
    </Link>
  );
}
