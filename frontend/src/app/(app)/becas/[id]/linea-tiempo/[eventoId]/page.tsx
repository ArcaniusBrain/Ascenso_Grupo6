import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { ArrowLeft } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { DetalleEvento } from "@/components/linea-tiempo/DetalleEvento";
import { CLASES_ENLACE_TERCIARIO } from "@/components/linea-tiempo/enlaces";
import { Aviso } from "@/components/ui/Aviso";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { textoPeriodo, tonoFranjaBeca } from "@/lib/becas/presentacion";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";
import type { EventoLineaTiempoResponse } from "@/lib/contratos/s6-linea-tiempo";
import { formatearFechaHora } from "@/lib/formato";
import { armarRutaEvento, hrefLineaTiempo, leerPagina } from "@/lib/linea-tiempo/consulta";
import { consultarLineaTiempo } from "@/lib/linea-tiempo/servidor";

export const metadata: Metadata = { title: "Evento de la línea de tiempo" };

/**
 * Detalle de un evento de la línea de tiempo (RF-28 · HU-28.1 pasos 4 y 7; design D5). De solo lectura: el único
 * enlace es «Volver a la línea de tiempo», que conserva la página de la que se venía.
 */
export default async function EventoLineaTiempoPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string; eventoId: string }>;
  searchParams: Promise<{ pagina?: string | string[] }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [{ id, eventoId }, consulta] = await Promise.all([params, searchParams]);
  const pagina = leerPagina(consulta.pagina);

  const [respuesta, beca, listaPeriodos] = await Promise.all([
    consultarLineaTiempo<EventoLineaTiempoResponse>(armarRutaEvento(id, eventoId)),
    obtenerDelServicio<ResumenBecaDto>(`/api/v1/becas/${encodeURIComponent(id)}`, "No se pudo consultar la beca."),
    cargarListaPeriodosServidor(),
  ]);
  if (respuesta.tipo === "login") {
    redirect("/login");
  }
  const periodoActual = listaPeriodos?.periodoActual ?? null;
  // Mismo color que «Mi beca»; si S4 no responde, el azul por defecto.
  const tono = beca.ok ? tonoFranjaBeca(beca.datos.estado) : undefined;
  const volver = (
    <Link href={hrefLineaTiempo(id, pagina)} className={`${CLASES_ENLACE_TERCIARIO} -ml-4 w-fit`}>
      <ArrowLeft className="size-4" aria-hidden="true" />
      Volver a la línea de tiempo
    </Link>
  );

  if (respuesta.tipo === "aviso") {
    return (
      <FranjaEstado tono={tono} usuario={usuario} periodoActual={periodoActual} titulo="Línea de tiempo">
        <div className="flex flex-col gap-6">
          {volver}
          <Aviso tono={respuesta.tono}>{respuesta.mensaje}</Aviso>
        </div>
      </FranjaEstado>
    );
  }

  const { evento, actualizadoEnUtc } = respuesta.datos;
  const programa = beca.ok
    ? `${beca.datos.nombrePrograma ?? "Programa sin nombre registrado"}, ${textoPeriodo(beca.datos, periodoActual)}. `
    : "";

  return (
    <FranjaEstado
      tono={tono}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo={evento.etiqueta}
      subtitulo={`${programa}${formatearFechaHora(evento.ocurridoEn)}`}
    >
      <div className="flex max-w-[48rem] flex-col gap-6">
        <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-2">
          {volver}
          <p className="text-pequeno text-[var(--color-text-muted)]">Actualizado: {formatearFechaHora(actualizadoEnUtc)}</p>
        </div>
        <DetalleEvento evento={evento} />
      </div>
    </FranjaEstado>
  );
}
