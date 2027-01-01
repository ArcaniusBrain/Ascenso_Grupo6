"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { Bell, ChevronDown, LogOut, Menu, X } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { MarcaLogo } from "@/components/ui/Marca";
import { Avatar } from "@/components/ui/Avatar";
import {
  distribuirNavegacion,
  esSeccionActiva,
  filtrarNavegacionPorRoles,
  marcaActivaMas,
  obtenerIniciales,
  resolverDestinoCampana,
} from "@/lib/navegacion";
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
  const [masAbierto, setMasAbierto] = useState(false);
  const botonMas = useRef<HTMLButtonElement>(null);
  const contenedorMas = useRef<HTMLDivElement>(null);

  // El menú plegable y «Más» se cierran al navegar y con Escape.
  useEffect(() => {
    setMenuAbierto(false);
    setMasAbierto(false);
  }, [pathname]);
  useEffect(() => {
    if (!masAbierto) {
      return;
    }
    function cerrarConEscape(e: KeyboardEvent) {
      if (e.key === "Escape") {
        setMasAbierto(false);
        botonMas.current?.focus();
      }
    }
    function cerrarAlSalir(e: MouseEvent) {
      if (contenedorMas.current && !contenedorMas.current.contains(e.target as Node)) {
        setMasAbierto(false);
      }
    }
    window.addEventListener("keydown", cerrarConEscape);
    window.addEventListener("mousedown", cerrarAlSalir);
    return () => {
      window.removeEventListener("keydown", cerrarConEscape);
      window.removeEventListener("mousedown", cerrarAlSalir);
    };
  }, [masAbierto]);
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
  const destinoCampana = resolverDestinoCampana(usuario.roles);
  const { lugares, masEnLg, masEnXl, masEnAncho } = distribuirNavegacion(secciones.length);
  const { activa: marcaMas } = marcaActivaMas(
    secciones.findIndex((item) => item.activo),
    secciones.length
  );
  // «Más» se ve activo solo en los anchos en que la sección actual está dentro del desplegable.
  const TEXTO_MAS: Record<string, string> = {
    siempre: "text-[var(--color-text-on-brand)]",
    "max-xl": "text-[var(--color-text-on-brand)] xl:text-[var(--color-text-on-brand-muted)]",
    "max-min-[90rem]": "text-[var(--color-text-on-brand)] min-[90rem]:text-[var(--color-text-on-brand-muted)]",
  };
  const RAYA_MAS: Record<string, string> = {
    siempre: "bg-[var(--color-bg-surface)]",
    "max-xl": "bg-[var(--color-bg-surface)] xl:bg-transparent",
    "max-min-[90rem]": "bg-[var(--color-bg-surface)] min-[90rem]:bg-transparent",
  };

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
          {secciones.map((item, i) => {
            const activo = item.activo;

            return (
              <Link
                key={item.id}
                href={item.href}
                aria-current={activo ? "page" : undefined}
                className={`ascenso-focus group ${lugares[i].enBarra} flex-col items-center gap-2 rounded-[var(--radius-sm)]`}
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
          {masEnLg ? (
            <div
              ref={contenedorMas}
              className={`relative ${!masEnXl ? "xl:hidden" : !masEnAncho ? "min-[90rem]:hidden" : ""}`}
            >
              <button
                type="button"
                ref={botonMas}
                aria-expanded={masAbierto}
                aria-controls="menu-mas"
                onClick={() => setMasAbierto((abierto) => !abierto)}
                className="ascenso-focus group flex cursor-pointer flex-col items-center gap-2 rounded-[var(--radius-sm)]"
              >
                <span
                  className={`inline-flex items-center gap-1 text-etiqueta font-medium whitespace-nowrap transition-colors ${
                    masAbierto
                      ? "text-[var(--color-text-on-brand)]"
                      : `${TEXTO_MAS[marcaMas] ?? "text-[var(--color-text-on-brand-muted)]"} group-hover:text-[var(--color-text-on-brand)]`
                  }`}
                >
                  Más
                  <ChevronDown className="size-4" aria-hidden="true" />
                </span>
                <span
                  aria-hidden="true"
                  className={`h-[2px] w-full ${RAYA_MAS[marcaMas] ?? "bg-transparent"}`}
                />
              </button>
              {masAbierto ? (
                <ul
                  id="menu-mas"
                  className="absolute top-full left-0 z-40 mt-2 flex min-w-[14rem] flex-col rounded-[var(--radius-md)] bg-[var(--color-bg-surface)] p-2 shadow-[0_0.0625rem_0.125rem_#0e21400f,0_0.75rem_2rem_#0e21401f]"
                >
                  {secciones.map((item, i) =>
                    lugares[i].enMas === null ? null : (
                      <li key={item.id} className={lugares[i].enMas ?? ""}>
                        <Link
                          href={item.href}
                          aria-current={item.activo ? "page" : undefined}
                          className={`ascenso-focus flex rounded-[var(--radius-sm)] px-3 py-2.5 text-cuerpo transition-colors hover:bg-[var(--color-bg-subtle)] ${
                            item.activo
                              ? "font-semibold text-[var(--color-text-brand)]"
                              : "text-[var(--color-text-primary)]"
                          }`}
                        >
                          {item.etiqueta}
                        </Link>
                      </li>
                    )
                  )}
                </ul>
              ) : null}
            </div>
          ) : null}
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

        {destinoCampana ? (
          <Link
            href={destinoCampana.href}
            aria-label="Notificaciones"
            title={destinoCampana.titulo}
            className="ascenso-focus inline-flex size-9 cursor-pointer items-center justify-center rounded-full text-[var(--color-icon-on-brand)] transition-colors hover:bg-white/10"
          >
            <Bell className="size-5" aria-hidden="true" />
          </Link>
        ) : (
          <button
            type="button"
            aria-label="Notificaciones"
            title="Notificaciones"
            className="ascenso-focus inline-flex size-9 cursor-pointer items-center justify-center rounded-full text-[var(--color-icon-on-brand)] transition-colors hover:bg-white/10"
          >
            <Bell className="size-5" aria-hidden="true" />
          </button>
        )}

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
