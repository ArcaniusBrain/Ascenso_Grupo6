import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { CLASES_ENLACE_TERCIARIO } from "@/components/linea-tiempo/enlaces";
import { FilasEsqueleto, ListaEventos } from "@/components/linea-tiempo/ListaEventos";
import { Aviso } from "@/components/ui/Aviso";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { LineaTiempoBecaResponse } from "@/lib/contratos/s6-linea-tiempo";
import { EVENTOS_SECCION, armarRutaLineaTiempo, hrefEvento, hrefLineaTiempo } from "@/lib/linea-tiempo/consulta";
import { ordenCronologico } from "@/lib/linea-tiempo/presentacion";
import { consultarLineaTiempo } from "@/lib/linea-tiempo/servidor";

async function EventosRecientes({ becaId }: { becaId: string }) {
  const resultado = await consultarLineaTiempo<LineaTiempoBecaResponse>(
    armarRutaLineaTiempo(becaId, { orden: "desc", tamanoPagina: EVENTOS_SECCION })
  );
  if (resultado.tipo === "login") {
    redirect("/login");
  }
  // Un fallo de S6 ocupa el lugar de la lista, sin «Ver todo», y no tumba el resto de «Mi beca» (design D6).
  if (resultado.tipo === "aviso") {
    return (
      <Aviso tono={resultado.tono} className="mt-2">
        {resultado.mensaje}
      </Aviso>
    );
  }

  const eventos = ordenCronologico(resultado.datos.eventos);
  return (
    <>
      <ListaEventos eventos={eventos} hrefEvento={(e) => hrefEvento(becaId, e.eventoId)} />
      <div className="flex justify-end">
        <Link href={hrefLineaTiempo(becaId)} className={CLASES_ENLACE_TERCIARIO}>
          Ver todo
        </Link>
      </div>
    </>
  );
}

/**
 * Sección «Línea de tiempo» de «Mi beca» (Figma 09, nodo 26:768; RF-28 · HU-28.1): los últimos eventos de la beca en
 * orden cronológico, cada uno con su detalle, y «Ver todo». Solo lectura: no ofrece editar ni eliminar.
 */
export function LineaTiempoSeccion({ ctx }: { ctx: ContextoSeccion }) {
  return (
    <SeccionPanel titulo="Línea de tiempo">
      <Suspense fallback={<FilasEsqueleto cantidad={EVENTOS_SECCION} />}>
        <EventosRecientes becaId={ctx.beca.becaId} />
      </Suspense>
    </SeccionPanel>
  );
}
