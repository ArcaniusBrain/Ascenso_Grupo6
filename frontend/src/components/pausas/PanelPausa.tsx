"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { PanelReactivarPausa, type BecaAReactivar } from "@/components/pausas/PanelReactivarPausa";
import { PanelResolverPausa, type SolicitudAResolver } from "@/components/pausas/PanelResolverPausa";
import type { VistaPausa } from "@/lib/pausas/vistaBecario";
import {
  etiquetaEstadoSolicitud,
  etiquetaMotivoPausa,
  textoDuracion,
  tonoEstadoSolicitud,
} from "@/lib/pausas/etiquetas";
import { formatearFechaCorta } from "@/lib/formato";

/**
 * Panel «Pausa» de «Mi beca» (design D2 y D3): la pausa vigente con su vencimiento (R20), las solicitudes con su
 * resolución y, solo para el coordinador, «Resolver» en las pendientes y «Reactivar» si hay una pausa vigente.
 */
export function PanelPausa({
  becaId,
  becario,
  programa,
  vista,
}: {
  becaId: string;
  becario: string;
  programa: string;
  vista: VistaPausa;
}) {
  const [aResolver, setAResolver] = useState<SolicitudAResolver | null>(null);
  const [aReactivar, setAReactivar] = useState<BecaAReactivar | null>(null);
  const [confirmacion, setConfirmacion] = useState<string | null>(null);
  // Resolver y Reactivar son solo de la coordinación: el titular solo sigue su solicitud.
  const esCoordinacion = !vista.esTitular;
  const vigente = vista.pausaVigente;

  return (
    <SeccionPanel
      titulo="Pausa"
      accion={
        vista.puedeReactivar && vigente ? (
          <Boton
            variante="secundario"
            onClick={() => {
              setConfirmacion(null);
              setAReactivar({ becaId, becario, programa, fechaVencimiento: vigente.fechaVencimiento });
            }}
          >
            Reactivar
          </Boton>
        ) : undefined
      }
    >
      <div className="flex flex-col gap-4 pt-2">
        {confirmacion ? <Aviso tono="exito">{confirmacion}</Aviso> : null}
        {vista.avisoNoActiva ? <Aviso tono="info">{vista.avisoNoActiva}</Aviso> : null}

        {vigente ? (
          <div>
            <FilaDato conBorde etiqueta="Estado" valor={<Estado tono="alerta" texto="En pausa" />} />
            <FilaDato
              conBorde={vista.solicitudes.length > 0}
              etiqueta="Hasta"
              valor={`${formatearFechaCorta(vigente.fechaVencimiento)}, 23:59`}
            />
          </div>
        ) : null}

        {vista.solicitudes.length > 0 ? (
          <ul aria-label="Solicitudes de pausa" className="flex flex-col">
            {vista.solicitudes.map((s) => (
              <li
                key={s.solicitudId}
                className="flex flex-col gap-2 border-b border-[var(--color-border-default)] py-4 last:border-b-0"
              >
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <p className="text-cuerpo font-semibold text-[var(--color-text-primary)]">
                    {etiquetaMotivoPausa(s.motivo)} · {textoDuracion(s.duracionMeses)}
                  </p>
                  <div className="flex items-center gap-3">
                    <Estado texto={etiquetaEstadoSolicitud(s.estado)} tono={tonoEstadoSolicitud(s.estado)} />
                    {esCoordinacion && s.estado.toUpperCase() === "PENDIENTE" ? (
                      <Boton
                        variante="secundario"
                        onClick={() => {
                          setConfirmacion(null);
                          setAResolver({
                            solicitudId: s.solicitudId,
                            becaId,
                            becario,
                            programa,
                            motivo: s.motivo,
                            duracionMeses: s.duracionMeses,
                            explicacion: s.explicacion,
                            solicitadaUtc: s.solicitadaUtc,
                          });
                        }}
                      >
                        Resolver
                      </Boton>
                    ) : null}
                  </div>
                </div>
                <p className="text-pequeno text-[var(--color-text-muted)]">
                  Solicitada el {formatearFechaCorta(s.solicitadaUtc)}
                  {s.resueltaUtc ? ` · resuelta el ${formatearFechaCorta(s.resueltaUtc)}` : ""}
                </p>
                {s.explicacion ? (
                  <p className="whitespace-pre-line text-cuerpo text-[var(--color-text-secondary)]">{s.explicacion}</p>
                ) : null}
                {s.justificacionResolucion ? (
                  <p className="text-cuerpo text-[var(--color-text-primary)]">
                    <span className="text-[var(--color-text-secondary)]">Justificación: </span>
                    {s.justificacionResolucion}
                  </p>
                ) : null}
              </li>
            ))}
          </ul>
        ) : null}
      </div>

      {esCoordinacion ? (
        <>
          <PanelResolverPausa
            solicitud={aResolver}
            onCerrar={() => setAResolver(null)}
            onResuelta={(mensaje) => {
              setAResolver(null);
              setConfirmacion(mensaje);
            }}
          />
          <PanelReactivarPausa
            beca={aReactivar}
            onCerrar={() => setAReactivar(null)}
            onRegistrada={(mensaje) => {
              setAReactivar(null);
              setConfirmacion(mensaje);
            }}
          />
        </>
      ) : null}
    </SeccionPanel>
  );
}
