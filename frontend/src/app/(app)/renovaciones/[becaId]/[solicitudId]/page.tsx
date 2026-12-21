import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { EnlaceBoton } from "@/components/renovacion/EnlaceBoton";
import { ResolverRenovacionVista } from "@/components/renovacion/ResolverRenovacionVista";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import type { PresupuestoProgramaDto } from "@/lib/contratos/s2";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";
import type { SolicitudRenovacionDetalleDto } from "@/lib/contratos/s4-renovacion";
import { formatearFechaHora, formatearMoneda } from "@/lib/formato";
import { estadoEvaluacion, estadoSolicitud } from "@/lib/renovacion/etiquetas";
import { admiteDecision, NOTA_MONTO, notaCompromiso, SIN_PRESUPUESTO } from "@/lib/renovacion/resolucion";

export const metadata: Metadata = { title: "Solicitud de renovación" };

/** Cifra de la franja («Dato/KPI» de Figma 27: Bricolage Grotesque 34/38, semibold). */
function Cifra({ etiqueta, valor }: { etiqueta: string; valor: string }) {
  return (
    <div className="flex flex-col gap-1">
      <span className="text-etiqueta font-medium text-[var(--color-text-on-brand-muted)]">{etiqueta}</span>
      <span className="font-display text-[2.125rem] font-semibold leading-[2.375rem] tracking-[-0.02em] text-[var(--color-text-on-brand)]">
        {valor}
      </span>
    </div>
  );
}

/**
 * Detalle de una solicitud de renovación para el coordinador del programa (HU-26.2 pasos 1 a 5): la solicitud, la
 * última evaluación de cumplimiento y el presupuesto del programa (Figma 27, nodo 78:808): franja turquesa con las cifras
 * del presupuesto, «Solicitud» y «Última evaluación» a la izquierda y «Decisión» a la derecha.
 */
export default async function SolicitudRenovacionPage({
  params,
}: {
  params: Promise<{ becaId: string; solicitudId: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const { becaId, solicitudId } = await params;

  const [listaPeriodos, detalle, beca] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<SolicitudRenovacionDetalleDto>(
      `/api/v1/becas/${encodeURIComponent(becaId)}/renovaciones/${encodeURIComponent(solicitudId)}`,
      "No se pudo consultar la solicitud de renovación."
    ),
    obtenerDelServicio<ResumenBecaDto>(`/api/v1/becas/${encodeURIComponent(becaId)}`, "No se pudo consultar la beca."),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;
  const volver = (
    <EnlaceBoton href="/renovaciones" variante="secundarioSobreColor">
      Volver a renovaciones
    </EnlaceBoton>
  );

  // Una solicitud ajena o inexistente se muestra sin datos, con el mensaje de S4 (HU-26.2 Escenario 9).
  if (!detalle.ok) {
    return (
      <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Solicitud de renovación" acciones={volver}>
        <Aviso tono={detalle.status === 403 || detalle.status === 404 ? "info" : "peligro"}>{detalle.mensaje}</Aviso>
      </FranjaEstado>
    );
  }

  const { solicitud, ultimaEvaluacion } = detalle.datos;
  const presupuesto = beca.ok
    ? await obtenerDelServicio<PresupuestoProgramaDto>(
        `/api/v1/programas/${encodeURIComponent(beca.datos.programaId)}/presupuesto`,
        SIN_PRESUPUESTO
      )
    : null;
  const evaluacion = estadoEvaluacion(ultimaEvaluacion?.resultado);
  const pendiente = admiteDecision(detalle.datos);
  const nombre = beca.ok ? (beca.datos.nombreTitular ?? "Becario sin nombre registrado") : "Solicitud de renovación";

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo={nombre}
      estadoBadge={<Estado {...estadoSolicitud(solicitud.estado)} />}
      subtitulo={`Renovación para ${solicitud.codigoPeriodo}${beca.ok && beca.datos.nombrePrograma ? `, ${beca.datos.nombrePrograma}` : ""}.`}
      acciones={volver}
      cifras={
        presupuesto?.ok ? (
          <div className="flex flex-wrap gap-x-12 gap-y-6 md:pb-12">
            <Cifra etiqueta="Disponible" valor={formatearMoneda(presupuesto.datos.presupuestoDisponible, presupuesto.datos.moneda)} />
            <Cifra
              etiqueta="Renovaciones pendientes"
              valor={formatearMoneda(presupuesto.datos.comprometidoRenovacionesPendientes, presupuesto.datos.moneda)}
            />
          </div>
        ) : undefined
      }
    >
      <div className="grid grid-cols-1 gap-12 lg:grid-cols-2 lg:gap-16">
        <div className="flex flex-col gap-12">
          <SeccionPanel titulo="Solicitud">
            {!beca.ok ? <Aviso tono="peligro" className="mt-4">{beca.mensaje}</Aviso> : null}
            <FilaDato conBorde etiqueta="Periodo" valor={solicitud.codigoPeriodo} />
            <FilaDato conBorde etiqueta="Solicitada" valor={formatearFechaHora(solicitud.solicitadaUtc)} />
            <FilaDato conBorde etiqueta="Beca" valor={<Estado texto={etiquetaEstadoBeca(detalle.datos.estadoBeca)} tono={tonoEstadoBeca(detalle.datos.estadoBeca)} />} />
            <FilaDato etiqueta="Monto" valor={formatearMoneda(solicitud.montoComprometido, solicitud.moneda)} />
            <div className="flex flex-col gap-1 pb-2 text-pequeno text-[var(--color-text-muted)]">
              <p>{NOTA_MONTO}</p>
              <p>{notaCompromiso(solicitud.excedeDuracionOriginal)}</p>
            </div>
          </SeccionPanel>

          <SeccionPanel titulo="Última evaluación">
            <FilaDato conBorde={Boolean(ultimaEvaluacion)} etiqueta="Cumplimiento" valor={<Estado {...evaluacion} />} />
            {ultimaEvaluacion ? (
              <>
                <FilaDato conBorde etiqueta="Periodo evaluado" valor={ultimaEvaluacion.codigoPeriodo} />
                <FilaDato etiqueta="Evaluada" valor={formatearFechaHora(ultimaEvaluacion.evaluadoUtc)} />
              </>
            ) : null}
          </SeccionPanel>

          {presupuesto && !presupuesto.ok ? (
            <SeccionPanel titulo="Presupuesto del programa">
              <Aviso tono="alerta" className="mt-4">{SIN_PRESUPUESTO}</Aviso>
            </SeccionPanel>
          ) : null}
        </div>

        <div>
          {pendiente ? (
            <ResolverRenovacionVista becaId={becaId} solicitudId={solicitudId} />
          ) : (
            <SeccionPanel titulo="Decisión">
              <FilaDato conBorde etiqueta="Solicitud" valor={<Estado {...estadoSolicitud(solicitud.estado)} />} />
              {detalle.datos.resueltaUtc ? (
                <FilaDato conBorde etiqueta="Resuelta" valor={formatearFechaHora(detalle.datos.resueltaUtc)} />
              ) : null}
              {detalle.datos.justificacionResolucion ? (
                <div className="flex flex-col gap-1 py-4 text-cuerpo">
                  <span className="text-[var(--color-text-secondary)]">Justificación</span>
                  <p className="text-[var(--color-text-primary)]">{detalle.datos.justificacionResolucion}</p>
                </div>
              ) : null}
            </SeccionPanel>
          )}
        </div>
      </div>
    </FranjaEstado>
  );
}
