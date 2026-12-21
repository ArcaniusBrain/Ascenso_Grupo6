import { Aviso } from "@/components/ui/Aviso";
import { EscaleraDesembolsos } from "@/components/ui/EscaleraDesembolsos";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { DesembolsosBeca } from "@/components/desembolsos/DesembolsosBeca";
import { desembolsosEscalera } from "@/lib/desembolsos/calendario";
import { cargarCalendarioServidor } from "@/lib/desembolsos/servidor";
import { esFinanzas } from "@/lib/desembolsos/roles";
import type { ContextoSeccion } from "@/lib/becas/secciones";

/**
 * Pestaña «Desembolsos» de «Mi beca» (HU-19.1, HU-20.1, HU-20.2; mostrar-desembolsos-pagos D4 y D5). Si S4 niega el
 * acceso, se muestra su mensaje sin ningún dato del calendario (HU-19.1 Escenario 9).
 */
export async function SeccionDesembolsos({ ctx }: { ctx: ContextoSeccion }) {
  const resultado = await cargarCalendarioServidor(ctx.beca.becaId);
  if (!resultado.ok) {
    return (
      <SeccionPanel titulo="Desembolsos">
        <div className="pt-4">
          <Aviso tono="peligro">{resultado.mensaje}</Aviso>
        </div>
      </SeccionPanel>
    );
  }
  return (
    <DesembolsosBeca
      calendarioInicial={resultado.datos}
      becarioNombre={ctx.beca.nombreTitular ?? "Becario"}
      programaNombre={ctx.beca.nombrePrograma}
      esFinanzas={esFinanzas(ctx.usuario.roles)}
      esTitular={ctx.esTitular}
      periodoActual={ctx.periodoActual}
    />
  );
}

/** Escalera de desembolsos de la franja (Figma 09, nodo 26:710); sin calendario o sin acceso no se muestra. */
export async function FranjaDesembolsos({ ctx }: { ctx: ContextoSeccion }) {
  const resultado = await cargarCalendarioServidor(ctx.beca.becaId);
  if (!resultado.ok) {
    return null;
  }
  const peldanos = desembolsosEscalera(resultado.datos, ctx.periodoActual);
  return peldanos.length > 0 ? <EscaleraDesembolsos desembolsos={peldanos} /> : null;
}
