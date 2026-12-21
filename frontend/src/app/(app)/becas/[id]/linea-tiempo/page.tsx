import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { ArrowLeft } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { CLASES_ENLACE_SECUNDARIO, CLASES_ENLACE_TERCIARIO } from "@/components/linea-tiempo/enlaces";
import { ListaEventos } from "@/components/linea-tiempo/ListaEventos";
import { Aviso } from "@/components/ui/Aviso";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { textoPeriodo, tonoFranjaBeca } from "@/lib/becas/presentacion";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";
import type { LineaTiempoBecaResponse } from "@/lib/contratos/s6-linea-tiempo";
import { formatearFechaHora } from "@/lib/formato";
import {
  TAMANO_PAGINA_COMPLETA,
  armarRutaLineaTiempo,
  hrefEvento,
  hrefLineaTiempo,
  leerPagina,
} from "@/lib/linea-tiempo/consulta";
import { armarPaginacion, textoCantidadEventos } from "@/lib/linea-tiempo/paginacion";
import { consultarLineaTiempo } from "@/lib/linea-tiempo/servidor";

export const metadata: Metadata = { title: "Línea de tiempo" };

/**
 * Línea de tiempo completa de una beca (RF-28 · HU-28.1; design D1, D6 y D7): por páginas de 50, en orden cronológico
 * desde el otorgamiento y de solo lectura. S6 decide qué se ve; el resumen de S4 solo da el subtítulo.
 */
export default async function LineaTiempoPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ pagina?: string | string[] }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [{ id }, consulta] = await Promise.all([params, searchParams]);
  const pagina = leerPagina(consulta.pagina);

  const [linea, beca, listaPeriodos] = await Promise.all([
    consultarLineaTiempo<LineaTiempoBecaResponse>(
      armarRutaLineaTiempo(id, { pagina, tamanoPagina: TAMANO_PAGINA_COMPLETA })
    ),
    obtenerDelServicio<ResumenBecaDto>(`/api/v1/becas/${encodeURIComponent(id)}`, "No se pudo consultar la beca."),
    cargarListaPeriodosServidor(),
  ]);
  if (linea.tipo === "login") {
    redirect("/login");
  }
  const periodoActual = listaPeriodos?.periodoActual ?? null;
  // Mismo color que «Mi beca» (Figma 29); si S4 no responde, el azul por defecto.
  const tono = beca.ok ? tonoFranjaBeca(beca.datos.estado) : undefined;
  // Si S4 no responde, la vista sigue sin subtítulo: la autoridad sobre lo que se ve es S6.
  const subtitulo =
    linea.tipo === "ok" && beca.ok
      ? `${beca.datos.nombrePrograma ?? "Programa sin nombre registrado"}, ${textoPeriodo(beca.datos, periodoActual)}`
      : undefined;
  const volverBeca = (
    <Link href={`/becas/${encodeURIComponent(id)}`} className={`${CLASES_ENLACE_TERCIARIO} -ml-4 w-fit`}>
      <ArrowLeft className="size-4" aria-hidden="true" />
      Volver a la beca
    </Link>
  );

  if (linea.tipo === "aviso") {
    return (
      <FranjaEstado tono={tono} usuario={usuario} periodoActual={periodoActual} titulo="Línea de tiempo">
        <div className="flex flex-col gap-6">
          {volverBeca}
          <Aviso tono={linea.tono}>{linea.mensaje}</Aviso>
        </div>
      </FranjaEstado>
    );
  }

  const { eventos, total, tamanoPagina, actualizadoEnUtc } = linea.datos;
  const paginacion = armarPaginacion(total, pagina, tamanoPagina, (p) => hrefLineaTiempo(id, p));

  return (
    <FranjaEstado tono={tono} usuario={usuario} periodoActual={periodoActual} titulo="Línea de tiempo" subtitulo={subtitulo}>
      <div className="flex flex-col gap-6">
        <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2">
          {volverBeca}
          <p className="text-pequeno text-[var(--color-text-muted)]">Actualizado: {formatearFechaHora(actualizadoEnUtc)}</p>
        </div>

        <SeccionPanel
          titulo="Eventos"
          accion={<span className="text-etiqueta text-[var(--color-text-secondary)]">{textoCantidadEventos(total)}</span>}
        >
          {eventos.length > 0 ? (
            <ListaEventos
              eventos={eventos}
              conHora
              inicio={(pagina - 1) * tamanoPagina + 1}
              hrefEvento={(e) => hrefEvento(id, e.eventoId, pagina)}
            />
          ) : (
            <div className="flex flex-col items-start gap-3 py-4">
              <p className="text-cuerpo text-[var(--color-text-secondary)]">No hay eventos en esta página.</p>
              <Link href={hrefLineaTiempo(id)} className={CLASES_ENLACE_SECUNDARIO}>
                Ir a la primera página
              </Link>
            </div>
          )}
        </SeccionPanel>

        {paginacion && eventos.length > 0 ? (
          <nav
            aria-label="Páginas de la línea de tiempo"
            className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between"
          >
            <p className="text-etiqueta text-[var(--color-text-secondary)]" aria-current="page">
              {paginacion.texto}
            </p>
            <div className="grid grid-cols-2 gap-3 sm:flex">
              {paginacion.anterior ? (
                <Link href={paginacion.anterior} className={CLASES_ENLACE_SECUNDARIO}>
                  Anterior
                </Link>
              ) : (
                <span aria-hidden="true" />
              )}
              {paginacion.siguiente ? (
                <Link href={paginacion.siguiente} className={CLASES_ENLACE_SECUNDARIO}>
                  Siguiente
                </Link>
              ) : null}
            </div>
          </nav>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
