import Link from "next/link";
import type { ReactNode } from "react";

/**
 * Enlace de navegación con el aspecto de `Boton` (mismas medidas, radio y colores de sus variantes «Primario» y
 * «Terciario» de Figma): «Ver oferta», «Abrir beca», «← Mis ofertas» o el siguiente paso tras aceptar. Navegar es un
 * enlace, no un botón; por eso no se usa `Boton`.
 */
const BASE =
  "ascenso-focus inline-flex h-11 cursor-pointer items-center justify-center gap-2 rounded-[var(--radius-md)] px-4 text-cuerpo font-semibold leading-[1.25rem] transition-colors";

const VARIANTES = {
  primario:
    "bg-[var(--color-bg-brand)] text-[var(--color-text-on-brand)] hover:bg-[var(--color-bg-brand-hover)]",
  terciario: "bg-transparent text-[var(--color-text-brand)] hover:bg-[var(--color-bg-brand-soft)]",
} as const;

export function EnlaceBoton({
  href,
  variante = "terciario",
  icono,
  className = "",
  children,
}: {
  href: string;
  variante?: keyof typeof VARIANTES;
  icono?: ReactNode;
  className?: string;
  children: ReactNode;
}) {
  return (
    <Link href={href} className={`${BASE} ${VARIANTES[variante]} ${className}`}>
      {icono ? (
        <span className="inline-flex shrink-0 items-center" aria-hidden="true">
          {icono}
        </span>
      ) : null}
      <span>{children}</span>
    </Link>
  );
}
