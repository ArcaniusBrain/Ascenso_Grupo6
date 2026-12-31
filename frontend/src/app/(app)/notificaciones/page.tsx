import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { PanelNotificaciones } from "@/components/comunicaciones/PanelNotificaciones";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import {
  cargarCiclosNotificacionServidor,
  cargarNotificacionesProgramaServidor,
  cargarProgramasMapaServidor,
} from "@/lib/comunicaciones/servidor";

export const metadata: Metadata = { title: "Notificaciones y recordatorios" };

/**
 * Vista de configuración de notificaciones, recordatorios, envíos masivos y trazabilidad (RF-29 y RF-30).
 * La autorización definitiva sobre cada programa la impone S6 (403 "No tienes permiso para gestionar este programa.").
 */
export default async function NotificacionesPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const [listaPeriodos, { programas, mapaNombres }, ciclosCrudos] = await Promise.all([
    cargarListaPeriodosServidor(),
    cargarProgramasMapaServidor(),
    cargarCiclosNotificacionServidor(),
  ]);
  const ciclos = ciclosCrudos.map((c) => {
    const nombrePrograma = mapaNombres[c.programaId]?.trim() ?? "";
    const periodo = c.codigoPeriodo?.trim() ?? "";
    const esFallbackGenerico = c.nombre === periodo || c.nombre === `Ciclo ${c.id.slice(0, 8)}`;
    const nombre =
      esFallbackGenerico && nombrePrograma && periodo
        ? `${nombrePrograma} · ${periodo}`
        : c.nombre;
    return { ...c, nombre };
  });

  const asignados = new Set((sesion.programasAsignados ?? []).map((id) => id.trim()));
  const programasOrdenados =
    asignados.size > 0
      ? [...programas].sort((a, b) => Number(asignados.has(b.id)) - Number(asignados.has(a.id)))
      : programas;

  const programaInicialId = programasOrdenados[0]?.id ?? "";
  const inicial = programaInicialId
    ? await cargarNotificacionesProgramaServidor(programaInicialId)
    : { configuracion: null, registros: [], error: null };

  return (
    <PanelNotificaciones
      usuario={extraerUsuarioPublico(sesion)}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      programas={programasOrdenados}
      ciclos={ciclos}
      programaInicialId={programaInicialId}
      configuracionInicial={inicial.configuracion}
      registrosIniciales={inicial.registros}
      errorInicial={inicial.error}
    />
  );
}
