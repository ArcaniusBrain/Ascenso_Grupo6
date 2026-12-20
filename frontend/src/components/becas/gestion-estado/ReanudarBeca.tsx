"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { Modal } from "@/components/ui/Modal";
import { llamarApiBff } from "@/lib/bff/client";
import type { OperacionConfirmada } from "@/lib/contratos/s4-gestion-estado";
import { mensajeDe, problemaDeError } from "@/lib/gestion-estado-beca/errores";

/**
 * Ventana «Reanudar beca» (HU-21.2): la justificación. Si otro coordinador ya la reanudó, S4 responde 409 con su
 * mensaje, que se muestra tal cual mientras se recargan las acciones (HU-21.2 E6).
 */
export function ReanudarBeca({ becaId, abierto, onCerrar }: { becaId: string; abierto: boolean; onCerrar: () => void }) {
  const router = useRouter();
  const [justificacion, setJustificacion] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function cerrar() {
    if (enviando) {
      return;
    }
    setJustificacion("");
    setError(null);
    onCerrar();
  }

  async function confirmar(e: FormEvent) {
    e.preventDefault();
    setEnviando(true);
    setError(null);
    try {
      await llamarApiBff<OperacionConfirmada>(`/api/v1/becas/${encodeURIComponent(becaId)}/reanudar`, {
        method: "POST",
        body: { justificacion },
      });
      setJustificacion("");
      onCerrar();
      router.refresh();
    } catch (err) {
      const problema = problemaDeError(err);
      setError(mensajeDe(problema));
      if (problema.status === 409) {
        router.refresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto={abierto} onCerrar={cerrar} titulo="Reanudar beca" descripcion="La beca vuelve a estar activa.">
      <form onSubmit={confirmar} className="flex flex-col gap-5" noValidate>
        <CampoArea
          etiqueta="Justificación"
          value={justificacion}
          onChange={(e) => {
            setJustificacion(e.target.value);
            setError(null);
          }}
          rows={3}
        />

        {error ? <Aviso tono="peligro">{error}</Aviso> : null}

        <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
          <Boton variante="secundario" onClick={cerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" cargando={enviando}>
            Confirmar reanudación
          </Boton>
        </div>
      </form>
    </Modal>
  );
}
