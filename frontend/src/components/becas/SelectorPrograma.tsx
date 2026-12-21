"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { CampoSelect } from "@/components/ui/CampoSelect";

/** Elige el programa de la lista de becas y lo deja en `?programa=` (la consulta la hace el servidor). */
export function SelectorPrograma({
  programas,
  seleccionado,
}: {
  programas: { id: string; nombre: string }[];
  seleccionado: string | null;
}) {
  const router = useRouter();
  const params = useSearchParams();

  return (
    <CampoSelect
      etiqueta="Programa"
      value={seleccionado ?? ""}
      onChange={(e) => {
        const siguiente = new URLSearchParams(params.toString());
        siguiente.set("programa", e.target.value);
        router.push(`?${siguiente.toString()}`);
      }}
      placeholder={seleccionado ? undefined : "Elige un programa"}
      opciones={programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }))}
    />
  );
}
