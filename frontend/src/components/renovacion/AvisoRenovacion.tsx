"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { AvisoFranja } from "@/components/ui/AvisoFranja";
import { Boton } from "@/components/ui/Boton";
import type { SolicitarRenovacionCuerpo, SolicitudRenovacionDto } from "@/lib/contratos/s4-renovacion";
import { ejecutarOperacion, siguienteOperacionId } from "@/lib/renovacion/operacion";

function nuevoId(): string {
  return crypto.randomUUID();
}

/**
 * Aviso de la ventana de renovación de «Mi beca» (Figma 09, nodo 26:731) con la única acción primaria de la vista,
 * «Solicitar renovación» (HU-26.1 pasos 5 a 7). Tras solicitar, abre la pestaña «Renovación» con el estado que confirma
 * S4; un fallo de red o un 503 deja el botón para reintentar con el mismo `operationId` (design §5).
 */
export function AvisoRenovacion({ becaId, codigoPeriodo, texto }: { becaId: string; codigoPeriodo: string; texto: string }) {
  const router = useRouter();
  const [operationId, setOperationId] = useState(nuevoId);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function solicitar() {
    setEnviando(true);
    setError(null);
    const cuerpo: SolicitarRenovacionCuerpo = { codigoPeriodo, operationId };
    const resultado = await ejecutarOperacion<SolicitudRenovacionDto>(`/api/v1/becas/${encodeURIComponent(becaId)}/renovaciones`, {
      cuerpo,
      mensajeGenerico: "No se pudo registrar la solicitud de renovación.",
    });
    setOperationId(siguienteOperacionId(operationId, resultado, nuevoId));
    setEnviando(false);
    if (resultado.ok) {
      router.push(`/becas/${encodeURIComponent(becaId)}?pestana=renovacion`);
      router.refresh();
      return;
    }
    setError(resultado.problema.mensaje);
    // Una regla incumplida (409 o 422) puede venir de un estado viejo: se recarga lo que confirma S4.
    if (resultado.problema.status >= 400 && resultado.problema.status < 500) {
      router.refresh();
    }
  }

  return (
    <AvisoFranja
      tono="info"
      texto={
        <>
          {texto}
          {error ? (
            <span role="alert" className="mt-1 block font-normal text-[var(--color-text-danger)]">
              {error}
            </span>
          ) : null}
        </>
      }
      accion={
        <Boton variante="primario" cargando={enviando} onClick={solicitar} className="w-full sm:w-auto">
          Solicitar renovación
        </Boton>
      }
    />
  );
}
