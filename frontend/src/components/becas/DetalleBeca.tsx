import Link from "next/link";
import { Fragment, type ReactNode } from "react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Estado } from "@/components/ui/Estado";
import { entradasVisibles, navegacionTitular, pestanaActiva, pestanasVisibles, primerAviso } from "@/lib/becas/pestanas";
import { etiquetaEstadoBeca, fraseResumen, tonoEstadoBeca, tonoFranjaBeca } from "@/lib/becas/presentacion";
import { SECCIONES_BECA, type ContextoSeccion } from "@/lib/becas/secciones";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";

/**
 * «Mi beca» (Figma 09, nodo 26:642): franja con el estado y las acciones secundarias, un solo aviso con la acción
 * primaria, pestañas y las secciones que declara cada bloque en `SECCIONES_BECA` (design §6 y §10).
 */
export async function DetalleBeca({
  beca,
  usuario,
  periodoActual,
  pestanaPedida,
}: {
  beca: ResumenBecaDto;
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  pestanaPedida?: string;
}) {
  const esTitular = usuario.roles.some((r) => ["BECARIO", "POSTULANTE"].includes(r.toUpperCase()));
  const ctx: ContextoSeccion = { beca, usuario, esTitular, periodoActual };
  const visibles = entradasVisibles(SECCIONES_BECA, usuario.roles);
  const pestanas = pestanasVisibles(visibles);
  const activa = pestanaActiva(pestanaPedida, pestanas);

  const [acciones, avisos, franjas, contenidos] = await Promise.all([
    Promise.all(visibles.map((e) => (e.accionFranja ? e.accionFranja(ctx) : null))),
    Promise.all(visibles.map((e) => (e.aviso ? e.aviso(ctx) : null))),
    Promise.all(visibles.map((e) => (e.franja ? e.franja(ctx) : null))),
    Promise.all(
      visibles
        .filter((e) => e.pestana === activa)
        .map(async (e) => ({ id: e.id, columna: e.columna ?? "principal", nodo: await e.componente(ctx) }))
    ),
  ]);

  // Cada nodo lleva la clave de su entrada: son listas que arman varios bloques.
  const conClave = (nodos: ReactNode[]) =>
    nodos.flatMap((nodo, i) => (nodo ? [<Fragment key={visibles[i].id}>{nodo}</Fragment>] : []));
  const accionesFranja = conClave(acciones);
  const contenidoFranja = conClave(franjas);

  return (
    <FranjaEstado
      tono={tonoFranjaBeca(beca.estado)}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo={esTitular ? "Mi beca" : (beca.nombreTitular ?? "Beca")}
      estadoBadge={<Estado texto={etiquetaEstadoBeca(beca.estado)} tono={tonoEstadoBeca(beca.estado)} />}
      subtitulo={fraseResumen(beca, esTitular, periodoActual)}
      acciones={accionesFranja.length > 0 ? <>{accionesFranja}</> : undefined}
      cifras={contenidoFranja.length > 0 ? <>{contenidoFranja}</> : undefined}
      cifrasAlBorde
      aviso={primerAviso(avisos)}
      navegacion={esTitular ? navegacionTitular(beca.becaId, SECCIONES_BECA, usuario.roles, activa) : undefined}
    >
      {/* El titular ve las pestañas en la barra (Figma 09); la gestión, bajo la franja. */}
      {!esTitular && pestanas.length > 1 ? (
        <nav aria-label="Secciones de la beca" className="-mt-4 mb-10 flex gap-6 overflow-x-auto border-b border-[var(--color-border-default)]">
          {pestanas.map((p) => (
            <Link
              key={p.id}
              href={`?pestana=${p.id}`}
              aria-current={p.id === activa ? "page" : undefined}
              className={`ascenso-focus shrink-0 border-b-2 pb-3 text-etiqueta font-medium whitespace-nowrap ${
                p.id === activa
                  ? "border-[var(--color-bg-brand)] text-[var(--color-text-primary)]"
                  : "border-transparent text-[var(--color-text-muted)] hover:text-[var(--color-text-primary)]"
              }`}
            >
              {p.etiqueta}
            </Link>
          ))}
        </nav>
      ) : null}
      <ColumnasSecciones contenidos={contenidos} />
    </FranjaEstado>
  );
}

/**
 * Secciones de la pestaña en dos columnas desde `lg` (Figma 09: 888 + 64 + 360 de 1312). Una sección que no pinta nada
 * no deja hueco: su contenedor se oculta con `empty:hidden`.
 */
function ColumnasSecciones({ contenidos }: { contenidos: { id: string; columna: string; nodo: ReactNode }[] }) {
  const principal = contenidos.filter((c) => c.columna !== "lateral");
  const lateral = contenidos.filter((c) => c.columna === "lateral");
  const pila = (lista: typeof contenidos) => (
    <div className="flex min-w-0 flex-col gap-12">
      {lista.map((c) => (
        <div key={c.id} className="empty:hidden">
          {c.nodo}
        </div>
      ))}
    </div>
  );

  if (lateral.length === 0 || principal.length === 0) {
    return pila(contenidos);
  }
  return (
    <div className="grid gap-12 lg:grid-cols-[minmax(0,1fr)_22.5rem] lg:gap-16">
      {pila(principal)}
      {pila(lateral)}
    </div>
  );
}
