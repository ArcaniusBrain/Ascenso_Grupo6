"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { Modal } from "@/components/ui/Modal";
import { llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/ofertas/respuesta";
import type { RechazarOfertaRequest } from "@/lib/contratos/s4-ofertas";

/**
 * «Rechazar la oferta» (HU-16.2): pide la justificación y confirma con un botón de peligro (irreversible). Cancelar
 * cierra sin llamar al sistema (Escenario 3); los mensajes del sistema se muestran tal cual (por ejemplo, la
 * justificación de menos de 3 caracteres o «Esta oferta ya fue rechazada.»).
 */
export function ModalRechazarOferta({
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
    <Modal
      abierto={abierto}
      onCerrar={cerrar}
      titulo="Rechazar la oferta"
      descripcion="Al rechazarla, la oferta deja de estar disponible y no podrás aceptarla después."
    >
      <form className="flex flex-col gap-5" onSubmit={rechazar} noValidate>
        <CampoArea
          etiqueta="Justificación"
          value={justificacion}
          onChange={(e) => setJustificacion(e.target.value)}
          ayuda="Cuéntanos por qué rechazas la oferta."
          required
        />
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
          <Boton variante="secundario" onClick={cerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" variante="peligro" cargando={enviando}>
            Confirmar rechazo
          </Boton>
        </div>
      </form>
    </Modal>
  );
}
