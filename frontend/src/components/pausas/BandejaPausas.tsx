"use client";

import { useState, type ReactNode } from "react";
import Link from "next/link";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { PanelReactivarPausa, type BecaAReactivar } from "@/components/pausas/PanelReactivarPausa";
import { PanelResolverPausa, type SolicitudAResolver } from "@/components/pausas/PanelResolverPausa";
import type { FilaEnPausa, FilaPendiente } from "@/lib/pausas/bandeja";
import { textoBecario } from "@/lib/pausas/bandeja";
import { etiquetaMotivoPausa, TEXTOS_PAUSA, textoDuracion } from "@/lib/pausas/etiquetas";
import { formatearFechaCorta } from "@/lib/formato";

function EnlaceBecario({ becaId, nombre, cedula }: { becaId: string; nombre: string | null; cedula: string | null }) {
  return (
    <Link href={`/becas/${becaId}`} className="ascenso-focus hover:underline">
      {textoBecario(nombre, cedula)}
    </Link>
  );
}

/** Figma 28: el programa va en gris secundario y el resto de los datos de la fila en el color primario del texto. */
function Dato({ children }: { children: ReactNode }) {
  return <span className="text-[var(--color-text-primary)]">{children}</span>;
}

/**
 * Bandeja «Pausas» del coordinador (HU-27.1 paso 6, HU-27.2 FA-3 y FA-4; design D3): dos superficies, cada una con su
 * tabla. La bandeja no tiene primario propio: el único primario está dentro del panel abierto.
 */
export function BandejaPausas({
  pendientes,
  mensajePendientes,
  enPausa,
  mensajeEnPausa,
}: {
  pendientes: FilaPendiente[];
  mensajePendientes: string | null;
  enPausa: FilaEnPausa[];
  mensajeEnPausa: string | null;
}) {
  const [aResolver, setAResolver] = useState<SolicitudAResolver | null>(null);
  const [aReactivar, setAReactivar] = useState<BecaAReactivar | null>(null);
  const [confirmacion, setConfirmacion] = useState<string | null>(null);

  return (
    <div className="flex flex-col gap-12">
      {confirmacion ? <Aviso tono="exito">{confirmacion}</Aviso> : null}

      <SeccionPanel titulo="Solicitudes pendientes">
        {mensajePendientes ? (
          <Aviso tono="peligro" className="mt-4">
            {mensajePendientes}
          </Aviso>
        ) : (
          <TablaResponsive
            titulo="Solicitudes pendientes"
            filas={pendientes}
            claveFila={(f) => f.solicitudId}
            vacio={TEXTOS_PAUSA.sinPendientes}
            columnas={[
              {
                id: "becario",
                encabezado: "Becario",
                principal: true,
                celda: (f) => <EnlaceBecario becaId={f.becaId} nombre={f.nombreBecario} cedula={f.cedula} />,
              },
              { id: "programa", encabezado: "Programa", anchoRem: 12, celda: (f) => f.nombreProgramaMostrado },
              { id: "motivo", encabezado: "Motivo", anchoRem: 12, celda: (f) => <Dato>{etiquetaMotivoPausa(f.motivo)}</Dato> },
              { id: "duracion", encabezado: "Duración", anchoRem: 7, celda: (f) => <Dato>{textoDuracion(f.duracionMeses)}</Dato> },
              { id: "solicitada", encabezado: "Solicitada", anchoRem: 8, celda: (f) => <Dato>{formatearFechaCorta(f.solicitadaUtc)}</Dato> },
            ]}
            acciones={(f) => (
              <Boton
                variante="secundario"
                onClick={() => {
                  setConfirmacion(null);
                  setAResolver({
                    solicitudId: f.solicitudId,
                    becaId: f.becaId,
                    becario: textoBecario(f.nombreBecario, f.cedula),
                    programa: f.nombreProgramaMostrado,
                    motivo: f.motivo,
                    duracionMeses: f.duracionMeses,
                    explicacion: f.explicacion,
                    solicitadaUtc: f.solicitadaUtc,
                  });
                }}
              >
                Resolver
              </Boton>
            )}
          />
        )}
      </SeccionPanel>

      <SeccionPanel titulo="Becas en pausa">
        {mensajeEnPausa ? (
          <Aviso tono="peligro" className="mt-4">
            {mensajeEnPausa}
          </Aviso>
        ) : (
          <TablaResponsive
            titulo="Becas en pausa"
            filas={enPausa}
            claveFila={(f) => f.becaId}
            vacio={TEXTOS_PAUSA.sinBecasEnPausa}
            columnas={[
              {
                id: "becario",
                encabezado: "Becario",
                principal: true,
                celda: (f) => <EnlaceBecario becaId={f.becaId} nombre={f.nombreBecario} cedula={f.cedula} />,
              },
              { id: "programa", encabezado: "Programa", anchoRem: 12, celda: (f) => f.nombreProgramaMostrado },
              { id: "inicio", encabezado: "Inicio", anchoRem: 8, celda: (f) => <Dato>{formatearFechaCorta(f.inicioUtc)}</Dato> },
              {
                id: "vence",
                encabezado: "Vence",
                anchoRem: 12,
                // Incluido ese día hasta las 23:59 (R20); la que vence hoy se destaca y todavía se reactiva (HU-27.2 E8).
                celda: (f) => (
                  <span className="inline-flex flex-wrap items-center gap-2 text-[var(--color-text-primary)]">
                    {formatearFechaCorta(f.fechaVencimiento)}
                    {f.venceHoy ? <Estado tono="alerta" texto="Vence hoy" /> : null}
                  </span>
                ),
              },
            ]}
            acciones={(f) => (
              <Boton
                variante="secundario"
                onClick={() => {
                  setConfirmacion(null);
                  setAReactivar({
                    becaId: f.becaId,
                    becario: textoBecario(f.nombreBecario, f.cedula),
                    programa: f.nombreProgramaMostrado,
                    fechaVencimiento: f.fechaVencimiento,
                  });
                }}
              >
                Reactivar
              </Boton>
            )}
          />
        )}
      </SeccionPanel>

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
    </div>
  );
}
