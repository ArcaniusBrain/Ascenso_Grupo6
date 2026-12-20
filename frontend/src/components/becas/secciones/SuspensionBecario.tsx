import { Suspense } from "react";
import { EsqueletoSeccion } from "@/components/becas/gestion-estado/EsqueletoSeccion";
import { Aviso } from "@/components/ui/Aviso";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { SuspensionVigenteResponse } from "@/lib/contratos/s4-gestion-estado";
import { becaSuspendida, debeMostrarSuspensionBecario, textoRevision } from "@/lib/gestion-estado-beca/suspension";

/**
 * «Tu suspensión» (HU-21.1 flujo paso 8, Escenarios 1 y 5; design D3): aviso ámbar con el motivo, lo que debe
 * resolver y la fecha de revisión o que se resolverá de forma manual. Sin botón: «Hacer una consulta» va en la franja.
 * Con la beca no suspendida no consulta nada; una pausa la muestra el bloque de RF-27.
 */
export function SuspensionBecario({ ctx }: { ctx: ContextoSeccion }) {
  if (!becaSuspendida(ctx.beca.estado)) {
    return null;
  }
  return (
    <Suspense fallback={<EsqueletoSeccion titulo="Tu suspensión" filas={2} />}>
      <ContenidoSuspensionBecario ctx={ctx} />
    </Suspense>
  );
}

async function ContenidoSuspensionBecario({ ctx }: { ctx: ContextoSeccion }) {
  const { beca } = ctx;
  const suspension = await obtenerDelServicio<SuspensionVigenteResponse>(
    `/api/v1/becas/${encodeURIComponent(beca.becaId)}/suspension`,
    "No se pudo consultar la suspensión de tu beca."
  );

  if (!suspension.ok) {
    // 404 SUSPENSION_NO_VIGENTE: la beca cambió entre el resumen y esta consulta; no se pinta.
    return suspension.status === 404 ? null : <Aviso tono="peligro">{suspension.mensaje}</Aviso>;
  }
  if (!debeMostrarSuspensionBecario(beca.estado, suspension.datos)) {
    return null;
  }

  const s = suspension.datos;
  return (
    <Aviso tono="alerta" titulo="Tu beca está suspendida">
      <dl className="mt-3 flex flex-col gap-3">
        <div>
          <dt className="text-etiqueta font-medium">Motivo</dt>
          <dd className="text-[var(--color-text-primary)]">{s.motivo}</dd>
        </div>
        <div>
          <dt className="text-etiqueta font-medium">Lo que debes resolver</dt>
          <dd className="text-[var(--color-text-primary)]">{s.accionRequerida}</dd>
        </div>
        <div>
          <dt className="text-etiqueta font-medium">Fecha de revisión</dt>
          <dd className="text-[var(--color-text-primary)]">{textoRevision(s, "becario")}</dd>
        </div>
      </dl>
    </Aviso>
  );
}
