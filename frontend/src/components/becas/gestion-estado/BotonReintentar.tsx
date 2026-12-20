"use client";

import { useRouter } from "next/navigation";
import { Boton } from "@/components/ui/Boton";

/** Vuelve a pedir al servidor los datos de la vista (sección con error del sistema). */
export function BotonReintentar() {
  const router = useRouter();
  return (
    <Boton variante="terciario" className="-ml-4 mt-2" onClick={() => router.refresh()}>
      Reintentar
    </Boton>
  );
}
