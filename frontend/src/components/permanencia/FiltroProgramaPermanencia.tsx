"use client";

import { useRouter } from "next/navigation";
import { CampoSelect } from "@/components/ui/CampoSelect";
import type { OpcionPrograma } from "@/lib/permanencia/bandeja";

/**
 * Filtro «Programa» de la bandeja «Permanencia»: solo los programas asignados al coordinador. Deja el programa en
 * `?programa=` y el servidor vuelve a consultar S5 y S4 con `programaId` (design §5).
 */
export function FiltroProgramaPermanencia({
  opciones,
  seleccionado,
}: {
  opciones: OpcionPrograma[];
  seleccionado: string | null;
}) {
  const router = useRouter();
  return (
    <CampoSelect
      etiqueta="Programa"
      value={seleccionado ?? ""}
      onChange={(e) => router.push(e.target.value ? `/permanencia?programa=${encodeURIComponent(e.target.value)}` : "/permanencia")}
      placeholder="Todos mis programas"
      opciones={opciones}
    />
  );
}
