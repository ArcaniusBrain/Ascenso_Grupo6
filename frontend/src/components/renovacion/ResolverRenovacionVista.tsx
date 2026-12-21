"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import type { ResolucionRenovacionDto } from "@/lib/contratos/s4-renovacion";
import { ejecutarOperacion, siguienteOperacionId } from "@/lib/renovacion/operacion";
import { cuerpoDecision, rutaDecision, type Decision } from "@/lib/renovacion/resolucion";

function nuevoId(): string {
  return crypto.randomUUID();
}

/**
 * Decisión del coordinador sobre una solicitud pendiente (HU-26.2 pasos 3 a 5): justificación escrita, «Aprobar
 * renovación» como única acción primaria y «Rechazar» secundaria. El resultado lo confirma S4 al recargar la vista; un
 * error se muestra tal cual (E2, E8) y un 409 de concurrencia recarga (ADR-16).
 */
export function ResolverRenovacionVista({ becaId, solicitudId }: { becaId: string; solicitudId: string }) {
  const router = useRouter();
  const [justificacion, setJustificacion] = useState("");
  const [operationId, setOperationId] = useState(nuevoId);
  const [enCurso, setEnCurso] = useState<Decision | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function decidir(decision: Decision) {
    setEnCurso(decision);
    setError(null);
    const resultado = await ejecutarOperacion<ResolucionRenovacionDto>(rutaDecision(becaId, solicitudId, decision), {
      cuerpo: cuerpoDecision(justificacion, operationId),
      mensajeGenerico: "No se pudo registrar la decisión sobre la renovación.",
    });
    setOperationId(siguienteOperacionId(operationId, resultado, nuevoId));
    setEnCurso(null);
    if (resultado.ok) {
      setJustificacion("");
      router.refresh();
      return;
    }
    setError(resultado.problema.mensaje);
    if (resultado.problema.status === 409) {
      router.refresh();
    }
  }

  return (
    <SeccionPanel titulo="Decisión">
      <div className="flex flex-col gap-4 pt-4">
        <CampoArea
          etiqueta="Justificación"
          ayuda="Queda en el registro de decisiones de la beca."
          value={justificacion}
          onChange={(e) => setJustificacion(e.target.value)}
          required
          disabled={enCurso !== null}
        />
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        <div className="flex flex-col gap-3 sm:flex-row">
          <Boton variante="primario" cargando={enCurso === "aprobar"} disabled={enCurso !== null} onClick={() => decidir("aprobar")}>
            Aprobar renovación
          </Boton>
          <Boton variante="secundario" cargando={enCurso === "rechazar"} disabled={enCurso !== null} onClick={() => decidir("rechazar")}>
            Rechazar
          </Boton>
        </div>
      </div>
    </SeccionPanel>
  );
}
