"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { FILTROS_ESTADO } from "@/lib/renovacion/solicitudes";

/** Filtros de la bandeja: programa (los asignados) y estado; los deja en la dirección y la consulta la hace el servidor. */
export function FiltrosSolicitudes({
  programas,
  programa,
  estado,
}: {
  programas: { valor: string; etiqueta: string }[];
  programa: string | null;
  estado: string;
}) {
  const router = useRouter();
  const params = useSearchParams();

  function cambiar(clave: "programa" | "estado", valor: string) {
    const siguiente = new URLSearchParams(params.toString());
    if (valor) {
      siguiente.set(clave, valor);
    } else {
      siguiente.delete(clave);
    }
    router.push(`?${siguiente.toString()}`);
  }

  return (
    <div className="flex flex-col gap-4 md:flex-row">
      <CampoSelect
        etiqueta="Programa"
        className="md:max-w-sm"
        value={programa ?? ""}
        onChange={(e) => cambiar("programa", e.target.value)}
        placeholder="Todos mis programas"
        opciones={programas}
      />
      <CampoSelect
        etiqueta="Estado"
        className="md:max-w-[12rem]"
        value={estado}
        onChange={(e) => cambiar("estado", e.target.value)}
        opciones={FILTROS_ESTADO.map((f) => ({ valor: f.valor, etiqueta: f.etiqueta }))}
      />
    </div>
  );
}
