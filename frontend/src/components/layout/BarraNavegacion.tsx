"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { Bell, LogOut, Menu, X } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { MarcaLogo } from "@/components/ui/Marca";
import { Avatar } from "@/components/ui/Avatar";
import { esSeccionActiva, filtrarNavegacionPorRoles, obtenerIniciales } from "@/lib/navegacion";
import type { UsuarioSesionPublico } from "@/lib/auth/session";

/** Entrada de la barra cuando una vista la reemplaza (por ejemplo, las pestañas de «Mi beca» en Figma 09). */
export interface EntradaBarra {
  id: string;
  etiqueta: string;
  href: string;
  activo: boolean;
}

export interface BarraNavegacionProps {
  usuario: UsuarioSesionPublico;
  periodoActual?: string | null;
  /** Si llega, la barra muestra estas entradas en lugar de las secciones del rol. */
  navegacion?: EntradaBarra[];
}

export function BarraNavegacion({ usuario, periodoActual, navegacion }: BarraNavegacionProps) {
  const pathname = usePathname();
  const router = useRouter();
  const [cerrando, setCerrando] = useState(false);
  const [menuAbierto, setMenuAbierto] = useState(false);
  const botonMenu = useRef<HTMLButtonElement>(null);

  // El menú plegable se cierra al navegar y con Escape.
  useEffect(() => setMenuAbierto(false), [pathname]);
  useEffect(() => {
    if (!menuAbierto) {
      return;
    }
    function cerrarConEscape(e: KeyboardEvent) {
      if (e.key === "Escape") {
        setMenuAbierto(false);
        // El foco vuelve al botón que abrió el menú, para no perderse con el teclado.
        botonMenu.current?.focus();
      }
    }
    window.addEventListener("keydown", cerrarConEscape);
    return () => window.removeEventListener("keydown", cerrarConEscape);
  }, [menuAbierto]);

  const secciones: EntradaBarra[] =
    navegacion ??
    filtrarNavegacionPorRoles(usuario.roles).map((item) => ({
      id: item.id,
      etiqueta: item.etiqueta,
      href: item.href,
      activo: esSeccionActiva(pathname, item.href),
    }));
  const iniciales = obtenerIniciales(usuario.nombreCompleto);

  async function cerrarSesion() {
    setCerrando(true);
    try {
      await fetch("/api/auth/logout", { method: "POST", credentials: "same-origin" });
      router.replace("/login");
      router.refresh();
    } finally {
      setCerrando(false);
    }
  }

  return (
    <header className="flex w-full flex-wrap items-center justify-between gap-6">
      <div className="flex flex-wrap items-center gap-10">
        <Link href="/inicio" className="ascenso-focus rounded-[var(--radius-sm)]">
          <MarcaLogo variante="oscuro" />
        </Link>

        <nav aria-label="Navegación principal" className="hidden flex-wrap items-center gap-7 pt-2 lg:flex">
          {secciones.map((item) => {
            const activo = item.activo;

            return (
              <Link
                key={item.id}
                href={item.href}
                aria-current={activo ? "page" : undefined}
                className="ascenso-focus group flex flex-col items-center gap-2 rounded-[var(--radius-sm)]"
              >
                <span
                  className={`text-etiqueta font-medium whitespace-nowrap transition-colors ${
                    activo
                      ? "text-[var(--color-text-on-brand)]"
                      : "text-[var(--color-text-on-brand-muted)] group-hover:text-[var(--color-text-on-brand)]"
                  }`}
                >
                  {item.etiqueta}
                </span>
                <span
                  aria-hidden="true"
                  className={`h-[2px] w-full transition-colors ${
                    activo ? "bg-[var(--color-bg-surface)]" : "bg-transparent"
                  }`}
                />
              </Link>
            );
          })}
        </nav>
      </div>

      <div className="flex items-center gap-2 sm:gap-4">
        <button
          type="button"
          ref={botonMenu}
          aria-expanded={menuAbierto}
          aria-controls="menu-secciones"
          onClick={() => setMenuAbierto((abierto) => !abierto)}
          className="ascenso-focus inline-flex h-9 cursor-pointer items-center gap-2 rounded-[var(--radius-full)] border border-[var(--color-icon-on-brand)] px-3 text-etiqueta font-semibold text-[var(--color-text-on-brand)] transition-colors hover:bg-white/10 lg:hidden"
        >
          {menuAbierto ? <X className="size-4" aria-hidden="true" /> : <Menu className="size-4" aria-hidden="true" />}
          Menú
        </button>

        {periodoActual ? (
          <span className="hidden text-pequeno text-[var(--color-text-on-brand-muted)] whitespace-nowrap md:inline">
            Periodo {periodoActual}
          </span>
        ) : null}

        <button
          type="button"
          aria-label="Notificaciones"
          title="Notificaciones"
          className="ascenso-focus inline-flex size-9 cursor-pointer items-center justify-center rounded-full text-[var(--color-icon-on-brand)] transition-colors hover:bg-white/10"
        >
          <Bell className="size-5" aria-hidden="true" />
        </button>

        <div className="flex items-center gap-3">
          <Avatar iniciales={iniciales} />
          <span className="hidden text-cuerpo font-semibold leading-[1.375rem] text-[var(--color-text-on-brand)] sm:inline whitespace-nowrap">
            {usuario.nombreCompleto}
          </span>
        </div>

        <button
          type="button"
          onClick={cerrarSesion}
          disabled={cerrando}
          title="Cerrar sesión"
          aria-label="Cerrar sesión"
          className="ascenso-focus inline-flex size-9 cursor-pointer items-center justify-center rounded-full text-[var(--color-text-on-brand-muted)] transition-colors hover:bg-white/10 hover:text-white disabled:opacity-50"
        >
          <LogOut className="size-4" aria-hidden="true" />
        </button>
      </div>

      {menuAbierto ? (
        <nav
          id="menu-secciones"
          aria-label="Navegación principal"
          className="w-full rounded-[var(--radius-md)] bg-white/10 p-2 lg:hidden"
        >
          <ul className="flex flex-col">
            {secciones.map((item) => {
              const activo = item.activo;
              return (
                <li key={item.id}>
                  <Link
                    href={item.href}
                    aria-current={activo ? "page" : undefined}
                    className={`ascenso-focus flex rounded-[var(--radius-sm)] px-3 py-3 text-cuerpo font-medium transition-colors hover:bg-white/10 ${
                      activo ? "text-[var(--color-text-on-brand)]" : "text-[var(--color-text-on-brand-muted)]"
                    }`}
                  >
                    {item.etiqueta}
                  </Link>
                </li>
              );
            })}
          </ul>
          {periodoActual ? (
            <p className="px-3 pb-2 pt-1 text-pequeno text-[var(--color-text-on-brand-muted)] md:hidden">
              Periodo {periodoActual}
            </p>
          ) : null}
        </nav>
      ) : null}
    </header>
  );
}
