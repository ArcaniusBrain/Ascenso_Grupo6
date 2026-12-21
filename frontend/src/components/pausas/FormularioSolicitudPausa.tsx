"use client";

import { useId, useState } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import type { SolicitudPausaRegistrada } from "@/lib/contratos/s4-pausas";
import { mensajeDeError } from "@/lib/pausas/errores";
import { MOTIVOS_PAUSA, notaDuracionMaxima, TEXTOS_PAUSA } from "@/lib/pausas/etiquetas";
import { armarSolicitudPausa } from "@/lib/pausas/formularios";

export const ACCION_SOLICITAR_PAUSA = "solicitar-pausa";

/**
 * «Solicitar pausa» de la franja (Figma 09: secundario sobre color) y su formulario (HU-27.1, design D2). El formulario
 * se abre con `?accion=solicitar-pausa`, así el enlace se comparte y el botón Atrás lo cierra. No valida reglas de
 * negocio: envía lo escrito y muestra el `detail` de S4 tal cual, conservando lo escrito.
 */
export function FormularioSolicitudPausa({
  becaId,
  duracionMaxPausaMeses,
}: {
  becaId: string;
  duracionMaxPausaMeses: number | null;
}) {
  const router = useRouter();
  const pathname = usePathname();
  const parametros = useSearchParams();
  const abierto = parametros.get("accion") === ACCION_SOLICITAR_PAUSA;
  const formularioId = useId();

  const [motivo, setMotivo] = useState("");
  const [duracion, setDuracion] = useState("");
  const [explicacion, setExplicacion] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [registrada, setRegistrada] = useState(false);

  function urlCon(accion: string | null): string {
    const p = new URLSearchParams(parametros.toString());
    if (accion) {
      p.set("accion", accion);
    } else {
      p.delete("accion");
    }
    const query = p.toString();
    return query ? `${pathname}?${query}` : pathname;
  }

  function abrir() {
    setError(null);
    setRegistrada(false);
    router.push(urlCon(ACCION_SOLICITAR_PAUSA), { scroll: false });
  }

  function cerrar() {
    router.replace(urlCon(null), { scroll: false });
  }

  async function enviar() {
    setEnviando(true);
    setError(null);
    try {
      await llamarApiBff<SolicitudPausaRegistrada>(`/api/v1/becas/${encodeURIComponent(becaId)}/pausas`, {
        method: "POST",
        body: armarSolicitudPausa({ motivo, duracion, explicacion }),
      });
      setMotivo("");
      setDuracion("");
      setExplicacion("");
      setRegistrada(true);
      router.refresh();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo registrar la solicitud de pausa."));
    } finally {
      setEnviando(false);
    }
  }

  const nota = notaDuracionMaxima(duracionMaxPausaMeses);

  return (
    <>
      <Boton variante="secundarioSobreColor" onClick={abrir}>
        Solicitar pausa
      </Boton>
      <PanelLateral
        abierto={abierto}
        onCerrar={cerrar}
        titulo="Solicitar pausa"
        bloquearCierre={enviando}
        pie={
          registrada ? (
            <Boton variante="secundario" anchoCompleto onClick={cerrar}>
              Cerrar
            </Boton>
          ) : (
            // «Cancelar» terciario y «Enviar solicitud», el único primario; el envío va al formulario por su id.
            <div className="flex flex-col-reverse gap-3 sm:flex-row">
              <Boton variante="terciario" anchoCompleto onClick={cerrar} disabled={enviando}>
                Cancelar
              </Boton>
              <Boton type="submit" form={formularioId} anchoCompleto cargando={enviando}>
                Enviar solicitud
              </Boton>
            </div>
          )
        }
      >
        {registrada ? (
          <Aviso tono="exito">{TEXTOS_PAUSA.solicitudPendiente}</Aviso>
        ) : (
          <form
            id={formularioId}
            className="flex flex-col gap-6"
            noValidate
            onSubmit={(e) => {
              e.preventDefault();
              void enviar();
            }}
          >
            {nota ? <Aviso tono="info">{nota}</Aviso> : null}
            <CampoSelect
              etiqueta="Motivo"
              placeholder="Elige el motivo"
              opciones={MOTIVOS_PAUSA.map((m) => ({ valor: m.valor, etiqueta: m.etiqueta }))}
              value={motivo}
              onChange={(e) => setMotivo(e.target.value)}
              disabled={enviando}
            />
            <Campo
              etiqueta="Duración en meses"
              type="number"
              inputMode="numeric"
              min={1}
              step={1}
              value={duracion}
              onChange={(e) => setDuracion(e.target.value)}
              disabled={enviando}
            />
            <CampoArea
              etiqueta="Explicación (opcional)"
              value={explicacion}
              onChange={(e) => setExplicacion(e.target.value)}
              disabled={enviando}
            />

            {error ? <Aviso tono="peligro">{error}</Aviso> : null}
          </form>
        )}
      </PanelLateral>
    </>
  );
}
