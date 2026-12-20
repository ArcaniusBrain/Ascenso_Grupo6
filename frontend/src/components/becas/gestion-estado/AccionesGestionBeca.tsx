"use client";

import { useState } from "react";
import { Boton } from "@/components/ui/Boton";
import { ReanudarBeca } from "@/components/becas/gestion-estado/ReanudarBeca";
import { RevocarBeca, type DatosBecaRevocacion } from "@/components/becas/gestion-estado/RevocarBeca";
import { SuspenderBeca } from "@/components/becas/gestion-estado/SuspenderBeca";
import type { AccionGestion, BotonAccionGestion } from "@/lib/gestion-estado-beca/acciones";

/**
 * Botones de la sección «Estado de la beca» (design D3): solo los que S4 marca disponibles, «Revocar» en rojo y al
 * final, sin botón primario (cada ventana tiene el suyo).
 */
export function AccionesGestionBeca({
  becaId,
  botones,
  datos,
}: {
  becaId: string;
  botones: BotonAccionGestion[];
  datos: DatosBecaRevocacion;
}) {
  const [abierta, setAbierta] = useState<AccionGestion | null>(null);
  const cerrar = () => setAbierta(null);

  if (botones.length === 0) {
    return null;
  }

  return (
    <>
      <div className="flex flex-wrap gap-3">
        {botones.map((b) => (
          <Boton key={b.accion} variante={b.variante} onClick={() => setAbierta(b.accion)}>
            {b.etiqueta}
          </Boton>
        ))}
      </div>
      <SuspenderBeca becaId={becaId} abierto={abierta === "Suspender"} onCerrar={cerrar} />
      <ReanudarBeca becaId={becaId} abierto={abierta === "Reanudar"} onCerrar={cerrar} />
      <RevocarBeca becaId={becaId} datos={datos} abierto={abierta === "Revocar"} onCerrar={cerrar} />
    </>
  );
}
