import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { AuditoriaVista } from "@/components/fondos-auditoria/AuditoriaVista";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";

export const metadata: Metadata = { title: "Exportación para auditoría" };

/**
 * Exportación del uso de los fondos y del registro de decisiones para auditorías externas (RF-36 · HU-36.1). Solo
 * Dirección la ve en la navegación; la autorización la decide S6, que responde `403` a otro rol (Escenario 8).
 */
export default async function AuditoriaPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const [listaPeriodos, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudieron cargar los programas."),
  ]);

  return (
    <AuditoriaVista
      usuario={extraerUsuarioPublico(sesion)}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      programas={programas.ok ? programas.datos.map((p) => ({ id: p.id, nombre: p.nombre })) : []}
      errorProgramas={programas.ok ? null : "No se pudieron cargar los programas."}
    />
  );
}
