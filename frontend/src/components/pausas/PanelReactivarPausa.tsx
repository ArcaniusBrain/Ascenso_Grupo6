"use client";

import { useCallback, useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { OpcionesDecision } from "@/components/pausas/OpcionesDecision";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import type { OperacionBecaConfirmada, ReporteAcademico } from "@/lib/contratos/s4-pausas";
import { filasReporte, mensajeReactivacion, reporteMasReciente } from "@/lib/pausas/academico";
import { mensajeDeError, pideRecargar } from "@/lib/pausas/errores";
import { TEXTOS_PAUSA } from "@/lib/pausas/etiquetas";
import { armarReactivacion } from "@/lib/pausas/formularios";
import { formatearFechaCorta } from "@/lib/formato";

/** Lo que el panel necesita de la beca en pausa, venga de la bandeja o del detalle de la beca. */
export interface BecaAReactivar {
  becaId: string;
  becario: string;
  programa: string;
  fechaVencimiento: string;
}

const VERIFICACIONES = [
  { valor: "FAVORABLE", etiqueta: "Favorable" },
  { valor: "NO_FAVORABLE", etiqueta: "No favorable" },
] as const;

type Academico =
  | { fase: "cargando" }
  | { fase: "error"; mensaje: string }
  | { fase: "listo"; reporte: ReporteAcademico | null };

/**
 * Panel «Reactivar» (HU-27.2, design D3): primero la información académica más reciente de S5 y después el resultado
 * de la verificación y la justificación. Si S5 falla, «Registrar verificación» queda deshabilitado hasta que cargue.
 */
export function PanelReactivarPausa({
  beca,
  onCerrar,
  onRegistrada,
}: {
  beca: BecaAReactivar | null;
  onCerrar: () => void;
  onRegistrada: (mensaje: string) => void;
}) {
  const [enviando, setEnviando] = useState(false);
  return (
    <PanelLateral abierto={beca !== null} onCerrar={onCerrar} titulo="Reactivar beca" bloquearCierre={enviando}>
      {beca ? (
        <ContenidoReactivar
          key={beca.becaId}
          beca={beca}
          onCerrar={onCerrar}
          onRegistrada={onRegistrada}
          enviando={enviando}
          setEnviando={setEnviando}
        />
      ) : null}
    </PanelLateral>
  );
}

function ContenidoReactivar({
  beca,
  onCerrar,
  onRegistrada,
  enviando,
  setEnviando,
}: {
  beca: BecaAReactivar;
  onCerrar: () => void;
  onRegistrada: (mensaje: string) => void;
  enviando: boolean;
  setEnviando: (v: boolean) => void;
}) {
  const router = useRouter();
  const [academico, setAcademico] = useState<Academico>({ fase: "cargando" });
  const [verificacion, setVerificacion] = useState("");
  const [justificacion, setJustificacion] = useState("");
  const [error, setError] = useState<string | null>(null);

  const cargarReportes = useCallback(async () => {
    try {
      const reportes = await llamarApiBff<ReporteAcademico[]>(
        `/api/v1/reportes-academicos?becaId=${encodeURIComponent(beca.becaId)}`
      );
      setAcademico({ fase: "listo", reporte: reporteMasReciente(reportes ?? []) });
    } catch (e) {
      setAcademico({ fase: "error", mensaje: mensajeDeError(e, "No se pudo consultar la información académica.") });
    }
  }, [beca.becaId]);

  useEffect(() => {
    void cargarReportes();
  }, [cargarReportes]);

  function reintentar() {
    setAcademico({ fase: "cargando" });
    void cargarReportes();
  }

  async function registrar() {
    setEnviando(true);
    setError(null);
    try {
      const r = await llamarApiBff<OperacionBecaConfirmada>(
        `/api/v1/becas/${encodeURIComponent(beca.becaId)}/reactivar-tras-pausa`,
        { method: "POST", body: armarReactivacion({ opcion: verificacion, justificacion }) }
      );
      onRegistrada(mensajeReactivacion(r.estado));
      router.refresh();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo registrar la verificación."));
      if (pideRecargar(e)) {
        router.refresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <>
      <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
        <FilaDato etiqueta="Becario" valor={beca.becario} />
        <FilaDato etiqueta="Programa" valor={beca.programa} />
        <FilaDato etiqueta="Pausa hasta" valor={`${formatearFechaCorta(beca.fechaVencimiento)}, 23:59`} />
      </div>

      <section aria-labelledby="reactivar-academico" className="flex flex-col gap-2">
        <h3 id="reactivar-academico" className="font-display text-h3 font-semibold">
          Información académica más reciente
        </h3>
        {academico.fase === "cargando" ? (
          <p className="text-cuerpo text-[var(--color-text-secondary)]">Cargando…</p>
        ) : academico.fase === "error" ? (
          <div className="flex flex-col gap-3">
            <Aviso tono="peligro">{academico.mensaje}</Aviso>
            <div>
              <Boton variante="secundario" onClick={reintentar}>
                Reintentar
              </Boton>
            </div>
          </div>
        ) : academico.reporte === null ? (
          <p className="text-cuerpo text-[var(--color-text-secondary)]">{TEXTOS_PAUSA.sinReportes}</p>
        ) : (
          <div>
            {filasReporte(academico.reporte).map((f, i, todas) => (
              <FilaDato key={f.etiqueta} etiqueta={f.etiqueta} valor={f.valor} conBorde={i < todas.length - 1} />
            ))}
          </div>
        )}
      </section>

      <OpcionesDecision
        leyenda="Resultado de la verificación"
        opciones={VERIFICACIONES}
        valor={verificacion}
        onCambiar={setVerificacion}
        deshabilitado={enviando}
      />
      <CampoArea
        etiqueta="Justificación"
        value={justificacion}
        onChange={(e) => setJustificacion(e.target.value)}
        disabled={enviando}
      />

      {error ? <Aviso tono="peligro">{error}</Aviso> : null}

      <div className="flex flex-col-reverse gap-3 sm:flex-row">
        <Boton variante="terciario" anchoCompleto onClick={onCerrar} disabled={enviando}>
          Cancelar
        </Boton>
        <Boton anchoCompleto cargando={enviando} disabled={academico.fase !== "listo"} onClick={registrar}>
          Registrar verificación
        </Boton>
      </div>
    </>
  );
}
