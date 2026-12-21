import type { Metadata } from "next";
import { notFound, redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { AplicarConsecuenciaVista } from "@/components/permanencia/AplicarConsecuenciaVista";
import { Aviso } from "@/components/ui/Aviso";
import { BECARIO_SIN_NOMBRE, PROGRAMA_SIN_NOMBRE } from "@/lib/permanencia/bandeja";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";
import type { OpcionesConsecuenciaDto } from "@/lib/contratos/s4-permanencia";

export const metadata: Metadata = { title: "Aplicar consecuencia" };

/**
 * Aplicar la consecuencia de un incumplimiento (RF-25 · HU-25.2). S4 da las opciones del caso (política vigente y
 * estado de la beca); un caso de un programa ajeno responde 403 sin datos y uno que no existe, 404.
 */
export default async function AplicarConsecuenciaPage({
  params,
  searchParams,
}: {
  params: Promise<{ becaId: string }>;
  searchParams: Promise<{ evaluacion?: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [{ becaId }, { evaluacion }] = await Promise.all([params, searchParams]);
  if (!evaluacion) {
    notFound();
  }

  const [listaPeriodos, opciones, beca] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<OpcionesConsecuenciaDto>(
      `/api/v1/becas/${encodeURIComponent(becaId)}/consecuencias/opciones?evaluacionCumplimientoId=${encodeURIComponent(evaluacion)}`,
      "No se pudo consultar el caso."
    ),
    obtenerDelServicio<ResumenBecaDto>(`/api/v1/becas/${encodeURIComponent(becaId)}`, "No se pudo consultar la beca."),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  if (!opciones.ok && (opciones.status === 404 || opciones.status === 400)) {
    notFound();
  }
  if (!opciones.ok) {
    return (
      <FranjaEstado tono="proceso" usuario={usuario} periodoActual={periodoActual} titulo="Aplicar consecuencia">
        <Aviso tono={opciones.status === 403 ? "info" : "peligro"}>{opciones.mensaje}</Aviso>
      </FranjaEstado>
    );
  }

  const becario = (beca.ok && beca.datos.nombreTitular) || BECARIO_SIN_NOMBRE;
  const programa = (beca.ok && beca.datos.nombrePrograma) || PROGRAMA_SIN_NOMBRE;

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Aplicar consecuencia"
      subtitulo={`${becario} · ${programa} · periodo ${opciones.datos.codigoPeriodo}`}
    >
      <AplicarConsecuenciaVista
        becaId={becaId}
        evaluacionId={evaluacion}
        opciones={opciones.datos}
        becario={becario}
        programa={programa}
      />
    </FranjaEstado>
  );
}
