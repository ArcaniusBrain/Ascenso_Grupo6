import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { EstadoFinancieroVista } from "@/components/fondos-auditoria/EstadoFinancieroVista";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { EstadoFinancieroDto } from "@/lib/contratos/s6-fondos-auditoria";
import {
  interpretarConsulta,
  MENSAJE_ERROR_CONSULTA,
  rutaEstadoFinanciero,
} from "@/lib/fondos-auditoria/estadoFinanciero";

export const metadata: Metadata = { title: "Estado financiero" };

/**
 * Estado financiero de un programa (RF-23 · HU-23.1) para Finanzas y Dirección. Los programas salen de S2 y, con
 * `?programa=`, las cifras de S6 (cada consulta guarda la instantánea que se exporta). La autorización la decide S6:
 * otro rol recibe acceso denegado sin cifras (HU-23.1 FA-4).
 */
export default async function EstadoFinancieroPage({ searchParams }: { searchParams: Promise<{ programa?: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const { programa } = await searchParams;
  const programaId = programa?.trim() || null;

  const [listaPeriodos, programas, consulta] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudieron cargar los programas."),
    programaId ? obtenerDelServicio<EstadoFinancieroDto>(rutaEstadoFinanciero(programaId), MENSAJE_ERROR_CONSULTA) : null,
  ]);

  return (
    <EstadoFinancieroVista
      usuario={extraerUsuarioPublico(sesion)}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      programas={programas.ok ? programas.datos.map((p) => ({ id: p.id, nombre: p.nombre })) : []}
      programaId={programaId}
      resultado={interpretarConsulta(programaId, consulta)}
      errorProgramas={programas.ok ? null : "No se pudieron cargar los programas."}
    />
  );
}
