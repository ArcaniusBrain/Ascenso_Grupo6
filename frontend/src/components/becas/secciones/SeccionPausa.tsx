import { Suspense } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { FormularioSolicitudPausa } from "@/components/pausas/FormularioSolicitudPausa";
import { PanelPausa } from "@/components/pausas/PanelPausa";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { PausasBeca } from "@/lib/contratos/s4-pausas";
import type { ProgramaDetalleDto } from "@/lib/contratos/s2";
import { puedeSolicitarPausa, vistaPausa } from "@/lib/pausas/vistaBecario";

/**
 * Panel «Pausa» de «Mi beca» (RF-27; design D2 y D3 de `mostrar-pausa`): lo carga de S4 en el servidor y lo pinta el
 * cliente, que es quien abre los paneles de resolver y reactivar para el coordinador.
 */
export async function SeccionPausa({ ctx }: { ctx: ContextoSeccion }) {
  const { beca, esTitular } = ctx;
  const pausas = await obtenerDelServicio<PausasBeca>(
    `/api/v1/becas/${encodeURIComponent(beca.becaId)}/pausas`,
    "No se pudo consultar la pausa de la beca."
  );
  if (!pausas.ok) {
    return (
      <SeccionPanel titulo="Pausa">
        <Aviso tono="peligro" className="mt-4">
          {pausas.mensaje}
        </Aviso>
      </SeccionPanel>
    );
  }

  const vista = vistaPausa(pausas.datos, esTitular);
  if (!vista.mostrarPanel) {
    return null;
  }
  return (
    <PanelPausa
      becaId={beca.becaId}
      becario={beca.nombreTitular ?? "Becario sin nombre registrado"}
      programa={beca.nombrePrograma ?? "Programa sin nombre registrado"}
      vista={vista}
    />
  );
}

/**
 * «Solicitar pausa» en la franja (Figma 09): solo el becario titular con la beca *Activa*. La duración máxima del
 * programa sale de S2 como nota informativa; al navegador solo pasa ese número (el detalle trae donantes y aportes).
 */
export async function accionSolicitarPausa(ctx: ContextoSeccion) {
  if (!puedeSolicitarPausa(ctx.usuario.roles, ctx.esTitular, ctx.beca.estado)) {
    return null;
  }
  const programa = await obtenerDelServicio<ProgramaDetalleDto>(
    `/api/v1/programas/${encodeURIComponent(ctx.beca.programaId)}`,
    "No se pudo consultar el programa."
  );
  const duracionMax = programa.ok ? (programa.datos.condiciones?.duracionMaxPausaMeses ?? null) : null;
  return (
    <Suspense key="accion-pausa" fallback={null}>
      <FormularioSolicitudPausa becaId={ctx.beca.becaId} duracionMaxPausaMeses={duracionMax} />
    </Suspense>
  );
}
