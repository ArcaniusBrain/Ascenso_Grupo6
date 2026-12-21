import type { ReactNode } from "react";
import { BarraNavegacion, type EntradaBarra } from "@/components/layout/BarraNavegacion";
import type { UsuarioSesionPublico } from "@/lib/auth/session";

export type TonoFranja = "inicio" | "proceso" | "logrado";

const FONDO_FRANJA: Record<TonoFranja, string> = {
  inicio: "bg-[var(--color-bg-brand-strong)]",
  proceso: "bg-[var(--color-bg-accent-strong)]",
  logrado: "bg-[var(--color-bg-success-strong)]",
};

/**
 * Franja de estado full-width del sistema visual ASCENSO:
 * contiene la barra de navegación superior, la portada de la vista y, opcionalmente,
 * la franja de cifras/KPIs siguiendo la escalera de color (azul -> turquesa -> verde).
 */
export function FranjaEstado({
  tono = "inicio",
  usuario,
  periodoActual,
  titulo,
  subtitulo,
  estadoBadge,
  acciones,
  cifras,
  cifrasAlBorde = false,
  aviso,
  navegacion,
  children,
}: {
  tono?: TonoFranja;
  usuario: UsuarioSesionPublico;
  periodoActual?: string | null;
  titulo: string;
  subtitulo?: ReactNode;
  estadoBadge?: ReactNode;
  acciones?: ReactNode;
  cifras?: ReactNode;
  /**
   * Las cifras llegan hasta el borde inferior de la franja desde `md` (la escalera de «Mi beca», Figma 09). Por defecto
   * dejan 3 rem de aire, como en las pantallas 07 y 08.
   */
  cifrasAlBorde?: boolean;
  /** Franja de aviso a todo el ancho entre la franja de estado y el contenido (Figma 22:61). */
  aviso?: ReactNode;
  /** Entradas que reemplazan a las del rol en la barra (Figma 09: pestañas de «Mi beca»). */
  navegacion?: EntradaBarra[];
  children?: ReactNode;
}) {
  return (
    <div className="flex min-h-screen flex-col bg-[var(--color-bg-surface)]">
      <div className={`${FONDO_FRANJA[tono]} w-full px-6 pt-6 lg:px-16`}>
        <div className="mx-auto max-w-contenido">
          <BarraNavegacion usuario={usuario} periodoActual={periodoActual} navegacion={navegacion} />

          <div className="flex flex-col justify-between gap-6 pb-12 pt-14 lg:flex-row lg:items-end lg:gap-8">
            <div className="flex min-w-0 flex-1 flex-col gap-4">
              <h1 className="font-display text-display font-bold leading-[3rem] tracking-[-0.03em] text-[var(--color-text-on-brand)] lg:text-portada lg:leading-[4rem]">
                {titulo}
              </h1>
              {estadoBadge || subtitulo ? (
                <div className="flex flex-wrap items-center gap-3">
                  {estadoBadge}
                  {subtitulo ? (
                    <p className="text-cuerpo leading-[1.375rem] text-[var(--color-text-on-brand-muted)]">
                      {subtitulo}
                    </p>
                  ) : null}
                </div>
              ) : null}
            </div>
            {acciones ? (
              <div className="flex shrink-0 flex-wrap items-center gap-3">{acciones}</div>
            ) : null}
          </div>

          {cifras ? <div className={cifrasAlBorde ? "pb-12 md:pb-0" : "pb-12"}>{cifras}</div> : null}
        </div>
      </div>

      {aviso}

      {children ? (
        <main className="mx-auto w-full max-w-pagina flex-1 px-6 py-12 lg:px-16">
          {children}
        </main>
      ) : null}
    </div>
  );
}
