"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { OpcionesDecision } from "@/components/pausas/OpcionesDecision";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import type { OperacionBecaConfirmada } from "@/lib/contratos/s4-pausas";
import { mensajeDeError, pideRecargar } from "@/lib/pausas/errores";
import { etiquetaMotivoPausa, TEXTOS_PAUSA, textoDuracion } from "@/lib/pausas/etiquetas";
import { armarResolucion } from "@/lib/pausas/formularios";
import { formatearFechaCorta } from "@/lib/formato";

/** Lo que el panel necesita de la solicitud, venga de la bandeja o del detalle de la beca. */
export interface SolicitudAResolver {
  solicitudId: string;
  becaId: string;
  becario: string;
  programa: string;
  motivo: string;
  duracionMeses: number;
  explicacion: string;
  solicitadaUtc: string;
}

const DECISIONES = [
  { valor: "APROBAR", etiqueta: "Aprobar" },
  { valor: "RECHAZAR", etiqueta: "Rechazar" },
] as const;

/**
 * Panel «Resolver solicitud» (HU-27.1 pasos 6 y 7, design D3): resumen, Aprobar o Rechazar sin opción por defecto,
 * justificación y un solo primario. El error se muestra tal cual y la solicitud sigue en la lista.
 */
export function PanelResolverPausa({
  solicitud,
  onCerrar,
  onResuelta,
}: {
  solicitud: SolicitudAResolver | null;
  onCerrar: () => void;
  onResuelta: (mensaje: string) => void;
}) {
  const router = useRouter();
  const [decision, setDecision] = useState("");
  const [justificacion, setJustificacion] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function cerrar() {
    setDecision("");
    setJustificacion("");
    setError(null);
    onCerrar();
  }

  async function registrar() {
    if (!solicitud) {
      return;
    }
    setEnviando(true);
    setError(null);
    try {
      await llamarApiBff<OperacionBecaConfirmada>(
        `/api/v1/becas/${encodeURIComponent(solicitud.becaId)}/pausas/${encodeURIComponent(solicitud.solicitudId)}/resolver`,
        { method: "POST", body: armarResolucion({ opcion: decision, justificacion }) }
      );
      setDecision("");
      setJustificacion("");
      onResuelta(TEXTOS_PAUSA.decisionRegistrada);
      router.refresh();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo registrar la decisión."));
      if (pideRecargar(e)) {
        router.refresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <PanelLateral
      abierto={solicitud !== null}
      onCerrar={cerrar}
      titulo="Resolver solicitud"
      bloquearCierre={enviando}
      pie={
        solicitud ? (
          // Figma 28: «Cancelar» terciario y «Registrar decisión», el único primario, a partes iguales.
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="terciario" anchoCompleto onClick={cerrar} disabled={enviando}>
              Cancelar
            </Boton>
            <Boton anchoCompleto cargando={enviando} onClick={registrar}>
              Registrar decisión
            </Boton>
          </div>
        ) : undefined
      }
    >
      {solicitud ? (
        <>
          <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
            <FilaDato etiqueta="Becario" valor={solicitud.becario} />
            <FilaDato etiqueta="Programa" valor={solicitud.programa} />
            <FilaDato etiqueta="Motivo" valor={etiquetaMotivoPausa(solicitud.motivo)} />
            <FilaDato etiqueta="Duración" valor={textoDuracion(solicitud.duracionMeses)} />
            <FilaDato etiqueta="Solicitada" valor={formatearFechaCorta(solicitud.solicitadaUtc)} />
            {solicitud.explicacion ? (
              <div className="flex flex-col gap-1 py-2 text-cuerpo">
                <span className="text-[var(--color-text-secondary)]">Explicación</span>
                <p className="whitespace-pre-line text-[var(--color-text-primary)]">{solicitud.explicacion}</p>
              </div>
            ) : null}
          </div>

          <OpcionesDecision
            leyenda="Decisión"
            opciones={DECISIONES}
            valor={decision}
            onCambiar={setDecision}
            deshabilitado={enviando}
          />
          <CampoArea
            etiqueta="Justificación"
            value={justificacion}
            onChange={(e) => setJustificacion(e.target.value)}
            disabled={enviando}
          />

          {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        </>
      ) : null}
    </PanelLateral>
  );
}
