import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { BandejaSuspensiones } from "@/components/becas/BandejaSuspensiones";
import type { SuspensionVigentePrograma } from "@/lib/contratos/s4-gestion-estado";
import { estadoBandeja } from "@/lib/gestion-estado-beca/bandeja";

export const metadata: Metadata = { title: "Suspensiones" };

function Cifra({ etiqueta, valor }: { etiqueta: string; valor: number }) {
  return (
    <div className="flex flex-col gap-1">
      <span className="text-etiqueta font-medium text-[var(--color-text-on-brand-muted)]">{etiqueta}</span>
      <span className="font-display text-display font-bold leading-[3rem] tracking-[-0.02em] text-white">{valor}</span>
    </div>
  );
}

/**
 * Suspensiones de los programas del coordinador (HU-21.3, RF-21): las que llegaron a su fecha de revisión en UTC-4
 * primero. La autoridad es S4: a otro rol responde 403 y se muestra su mensaje sin filas.
 */
export default async function SuspensionesPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [listaPeriodos, resultado] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<SuspensionVigentePrograma[]>(
      "/api/v1/becas/suspensiones/vigentes",
      "No se pudo consultar las suspensiones."
    ),
  ]);
  const bandeja = estadoBandeja(resultado);

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo="Suspensiones"
      subtitulo="Becas suspendidas de tus programas. Abre cada una para reanudarla o revocarla."
      cifras={
        bandeja.error ? undefined : (
          <div className="flex flex-wrap items-end gap-12">
            <Cifra etiqueta="Revisiones pendientes" valor={bandeja.pendientes} />
            <Cifra etiqueta="Becas suspendidas" valor={bandeja.filas.length} />
          </div>
        )
      }
    >
      {bandeja.error ? (
        <Aviso tono={resultado.ok || resultado.status === 403 ? "info" : "peligro"}>{bandeja.error}</Aviso>
      ) : (
        <SeccionPanel titulo="Becas suspendidas">
          <BandejaSuspensiones filas={bandeja.filas} />
        </SeccionPanel>
      )}
    </FranjaEstado>
  );
}
