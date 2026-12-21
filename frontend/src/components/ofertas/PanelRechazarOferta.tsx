"use client";

import { useId, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/ofertas/respuesta";
import type { RechazarOfertaRequest } from "@/lib/contratos/s4-ofertas";

/**
 * «Rechazar la oferta» (HU-16.2): formulario en el panel lateral (decisión de Sebas, 20-dic-2026) que pide la
 * justificación y confirma con un botón de peligro (irreversible). Cancelar cierra sin llamar al sistema (Escenario 3);
 * los mensajes del sistema se muestran tal cual (por ejemplo, la justificación de menos de 3 caracteres o «Esta oferta ya
 * fue rechazada.»).
 */
export function PanelRechazarOferta({
  ofertaId,
  abierto,
  onCerrar,
  onRechazada,
}: {
  ofertaId: string;
  abierto: boolean;
  onCerrar: () => void;
  onRechazada: () => void;
}) {
  const router = useRouter();
  const formularioId = useId();
  const [justificacion, setJustificacion] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  function cerrar() {
    setError(null);
    onCerrar();
  }

  async function rechazar(e: FormEvent) {
    e.preventDefault();
    setEnviando(true);
    setError(null);
    try {
      const cuerpo: RechazarOfertaRequest = { justificacion };
      await llamarApiBff(`/api/v1/ofertas/${encodeURIComponent(ofertaId)}/rechazar`, { method: "POST", body: cuerpo });
      setJustificacion("");
      onRechazada();
    } catch (err) {
      setError(mensajeDeError(err));
      router.refresh();
    } finally {
      setEnviando(false);
    }
  }

  return (
    <PanelLateral
      abierto={abierto}
      onCerrar={cerrar}
      titulo="Rechazar la oferta"
      bloquearCierre={enviando}
      pie={
        <div className="flex flex-col-reverse gap-3 sm:flex-row">
          <Boton variante="secundario" anchoCompleto onClick={cerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" form={formularioId} variante="peligro" anchoCompleto cargando={enviando}>
            Confirmar rechazo
          </Boton>
        </div>
      }
    >
      <p className="-mt-6 text-cuerpo text-[var(--color-text-secondary)]">
        Al rechazarla, la oferta deja de estar disponible y no podrás aceptarla después.
      </p>
      <form id={formularioId} className="flex flex-col gap-8" onSubmit={rechazar} noValidate>
        <CampoArea
          etiqueta="Justificación"
          value={justificacion}
          onChange={(e) => setJustificacion(e.target.value)}
          ayuda="Cuéntanos por qué rechazas la oferta."
          required
        />
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </form>
    </PanelLateral>
  );
}
