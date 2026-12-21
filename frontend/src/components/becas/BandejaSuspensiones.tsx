import Link from "next/link";
import { Estado } from "@/components/ui/Estado";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import type { SuspensionVigentePrograma } from "@/lib/contratos/s4-gestion-estado";
import { formatearFechaCorta } from "@/lib/formato";
import { revisionDeFila } from "@/lib/gestion-estado-beca/bandeja";

export const VACIO_BANDEJA = "No hay becas suspendidas en tus programas.";

/** «Abrir beca» es navegación con el aspecto del botón terciario de `Boton` (Figma 18, «Bloque/Fila de suspensión»). */
const CLASES_ENLACE_TERCIARIO =
  "ascenso-focus inline-flex h-11 items-center justify-center rounded-[var(--radius-md)] px-4 text-cuerpo font-semibold leading-[1.25rem] whitespace-nowrap text-[var(--color-text-brand)] transition-colors hover:bg-[var(--color-bg-brand-soft)]";

/**
 * Bandeja de suspensiones del coordinador (HU-21.3; design D3; Figma 18): tabla en pantallas anchas y tarjetas debajo
 * de `md`. Solo consulta: la decisión se toma en el detalle de la beca (HU-21.3 paso 6).
 */
export function BandejaSuspensiones({ filas }: { filas: SuspensionVigentePrograma[] }) {
  return (
    <TablaResponsive
      titulo="Becas suspendidas"
      filas={filas}
      claveFila={(f) => f.suspensionId}
      vacio={VACIO_BANDEJA}
      columnas={[
        {
          id: "becario",
          encabezado: "Becario",
          principal: true,
          celda: (f) => (
            <span className="flex flex-col gap-0.5">
              <span>{f.nombreBecario ?? "Becario sin nombre registrado"}</span>
              {f.cedula ? <span className="text-pequeno font-normal text-[var(--color-text-muted)]">{f.cedula}</span> : null}
            </span>
          ),
        },
        { id: "programa", encabezado: "Programa", anchoRem: 11, celda: (f) => f.nombrePrograma ?? "Programa sin nombre registrado" },
        {
          id: "motivo",
          encabezado: "Motivo",
          anchoRem: 16,
          celda: (f) => <span className="text-[var(--color-text-primary)]">{f.motivo}</span>,
        },
        {
          id: "fecha",
          encabezado: "Fecha de revisión",
          anchoRem: 9,
          celda: (f) => (
            <span className="text-[var(--color-text-primary)]">
              {f.fechaRevision && !f.indefinida ? formatearFechaCorta(f.fechaRevision) : "Sin fecha"}
            </span>
          ),
        },
        {
          id: "revision",
          encabezado: "Revisión",
          anchoRem: 11,
          celda: (f) => {
            const r = revisionDeFila(f);
            return <Estado texto={r.texto} tono={r.tono} />;
          },
        },
      ]}
      acciones={(f) => (
        <Link href={`/becas/${f.becaId}`} className={CLASES_ENLACE_TERCIARIO}>
          Abrir beca
        </Link>
      )}
    />
  );
}
