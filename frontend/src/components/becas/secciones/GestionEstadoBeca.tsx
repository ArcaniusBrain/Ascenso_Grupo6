import { Suspense } from "react";
import { AccionesGestionBeca } from "@/components/becas/gestion-estado/AccionesGestionBeca";
import { BotonReintentar } from "@/components/becas/gestion-estado/BotonReintentar";
import { EsqueletoSeccion } from "@/components/becas/gestion-estado/EsqueletoSeccion";
import { Aviso } from "@/components/ui/Aviso";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { etiquetaEstadoBeca } from "@/lib/becas/presentacion";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { AccionesBecaResponse, SuspensionVigenteResponse } from "@/lib/contratos/s4-gestion-estado";
import { armarAccionesGestion } from "@/lib/gestion-estado-beca/acciones";
import { muestraDatos } from "@/lib/gestion-estado-beca/errores";
import { becaSuspendida, textoRevision } from "@/lib/gestion-estado-beca/suspension";
import { formatearFechaCorta } from "@/lib/formato";

const TITULO = "Estado de la beca";

/**
 * Sección «Estado de la beca» del coordinador del programa (RF-21, RF-22; design D2 y D3): la suspensión vigente y
 * solo las acciones que S4 marca disponibles, con los motivos de lo que no procede.
 */
export function GestionEstadoBeca({ ctx }: { ctx: ContextoSeccion }) {
  return (
    <Suspense fallback={<EsqueletoSeccion titulo={TITULO} />}>
      <ContenidoGestionEstado ctx={ctx} />
    </Suspense>
  );
}

async function ContenidoGestionEstado({ ctx }: { ctx: ContextoSeccion }) {
  const { beca } = ctx;
  const ruta = `/api/v1/becas/${encodeURIComponent(beca.becaId)}`;
  const [acciones, suspension] = await Promise.all([
    obtenerDelServicio<AccionesBecaResponse>(`${ruta}/acciones`, "No se pudo consultar las acciones de la beca."),
    becaSuspendida(beca.estado)
      ? obtenerDelServicio<SuspensionVigenteResponse>(`${ruta}/suspension`, "No se pudo consultar la suspensión de la beca.")
      : null,
  ]);

  if (!acciones.ok) {
    return (
      <SeccionPanel titulo={TITULO}>
        <div className="pt-4">
          {muestraDatos(acciones.status) ? (
            <Aviso tono="peligro">
              {acciones.mensaje}
              <div>
                <BotonReintentar />
              </div>
            </Aviso>
          ) : (
            // 403: el mensaje de S4 tal cual, sin datos de la beca (HU-21.1 FA-7, HU-22.1 FA-6).
            <Aviso tono="info">{acciones.mensaje}</Aviso>
          )}
        </div>
      </SeccionPanel>
    );
  }

  const { botones, notas } = armarAccionesGestion(acciones.datos.acciones, acciones.datos.estado);
  const vigente = suspension?.ok && suspension.datos.tipo === "SUSPENSION" ? suspension.datos : null;
  // Sin suspensión vigente (404) no hay nada que mostrar; otro error se informa.
  const errorSuspension = suspension && !suspension.ok && suspension.status !== 404 ? suspension.mensaje : null;

  return (
    <SeccionPanel titulo={TITULO}>
      {vigente ? (
        <div>
          <FilaDato conBorde etiqueta="Motivo" valor={vigente.motivo} />
          <FilaDato conBorde etiqueta="Lo que el becario debe resolver" valor={vigente.accionRequerida} />
          <FilaDato conBorde etiqueta="Fecha de revisión" valor={textoRevision(vigente, "coordinador")} />
          <FilaDato conBorde etiqueta="Suspendida desde" valor={formatearFechaCorta(vigente.inicioUtc)} />
        </div>
      ) : null}

      <div className="flex flex-col gap-4 pt-6">
        {errorSuspension ? <Aviso tono="peligro">{errorSuspension}</Aviso> : null}
        {notas.length > 0 ? (
          <Aviso tono="info">
            {notas.map((n) => (
              <p key={n}>{n}</p>
            ))}
          </Aviso>
        ) : null}
        <AccionesGestionBeca
          becaId={beca.becaId}
          botones={botones}
          datos={{
            becario: beca.nombreTitular ?? "Becario sin nombre registrado",
            programa: beca.nombrePrograma ?? "Programa sin nombre registrado",
            estado: etiquetaEstadoBeca(acciones.datos.estado),
          }}
        />
      </div>
    </SeccionPanel>
  );
}
