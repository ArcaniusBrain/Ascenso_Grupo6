import Link from "next/link";
import { Estado } from "@/components/ui/Estado";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import type { SuspensionVigentePrograma } from "@/lib/contratos/s4-gestion-estado";
import { revisionDeFila } from "@/lib/gestion-estado-beca/bandeja";
import { formatearFechaRevision } from "@/lib/gestion-estado-beca/suspension";

export const VACIO_BANDEJA = "No hay becas suspendidas en tus programas.";

/**
 * Bandeja de suspensiones del coordinador (HU-21.3; design D3): tabla en pantallas anchas y tarjetas debajo de `md`.
 * Solo consulta: la decisión se toma en el detalle de la beca (HU-21.3 paso 6).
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
            <span className="flex flex-col">
              <span>{f.nombreBecario ?? "Becario sin nombre registrado"}</span>
              {f.cedula ? <span className="text-pequeno font-normal text-[var(--color-text-muted)]">{f.cedula}</span> : null}
            </span>
          ),
        },
        { id: "programa", encabezado: "Programa", anchoRem: 11, celda: (f) => f.nombrePrograma ?? "Programa sin nombre registrado" },
        { id: "motivo", encabezado: "Motivo", anchoRem: 16, celda: (f) => f.motivo },
        {
          id: "fecha",
          encabezado: "Fecha de revisión",
          anchoRem: 9,
          celda: (f) => (f.fechaRevision && !f.indefinida ? formatearFechaRevision(f.fechaRevision) : "Sin fecha"),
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
        <Link
          href={`/becas/${f.becaId}`}
          className="ascenso-focus text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
        >
          Abrir beca
        </Link>
      )}
    />
  );
}
