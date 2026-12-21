"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/ofertas/respuesta";
import type { CompromisoFirmadoDto } from "@/lib/contratos/s4-ofertas";

/**
 * «Acepto y firmo» (HU-17.2, sin código de un solo uso): abre las condiciones en el panel lateral (decisión de Sebas,
 * 20-dic-2026: el `Modal` centrado queda para confirmaciones cortas) para leerlas y firma. Tras firmar, o si el sistema
 * responde que ya no se puede (409), recarga la página para que la franja muestre el estado real de la beca.
 */
export function FirmarCompromiso({ becaId, condiciones }: { becaId: string; condiciones: string | null }) {
  const router = useRouter();
  const [abierto, setAbierto] = useState(false);
  const [firmando, setFirmando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function firmar() {
    setFirmando(true);
    setError(null);
    try {
      await llamarApiBff<CompromisoFirmadoDto>(`/api/v1/becas/${encodeURIComponent(becaId)}/compromiso/firmar`, {
        method: "POST",
      });
      setAbierto(false);
      router.refresh();
    } catch (e) {
      setError(mensajeDeError(e));
      router.refresh();
    } finally {
      setFirmando(false);
    }
  }

  return (
    <>
      <Boton
        onClick={() => {
          setError(null);
          setAbierto(true);
        }}
      >
        Leer y firmar
      </Boton>
      <PanelLateral
        abierto={abierto}
        onCerrar={() => setAbierto(false)}
        titulo="Compromiso del becario"
        bloquearCierre={firmando}
        pie={
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="secundario" anchoCompleto onClick={() => setAbierto(false)} disabled={firmando}>
              Cancelar
            </Boton>
            <Boton anchoCompleto onClick={firmar} cargando={firmando}>
              Acepto y firmo
            </Boton>
          </div>
        }
      >
        <p className="-mt-6 text-cuerpo text-[var(--color-text-secondary)]">
          Lee las condiciones antes de firmar. La firma queda registrada con la fecha de hoy.
        </p>
        <p className="whitespace-pre-line border-t-2 border-[var(--color-border-strong)] pt-4 text-cuerpo text-[var(--color-text-primary)]">
          {condiciones ?? "El programa no registró el texto de las condiciones."}
        </p>
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </PanelLateral>
    </>
  );
}
