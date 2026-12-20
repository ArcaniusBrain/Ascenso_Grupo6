import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { HistorialBecasVista } from "@/components/becas/HistorialBecasVista";
import {
  HISTORIAL_SIN_ACCESO,
  consultaCriterio,
  criterioDesdeParams,
  puedeUsarHistorial,
} from "@/lib/historial-becas/busqueda";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { HistorialBecasResponse } from "@/lib/contratos/s4-becas";

export const metadata: Metadata = { title: "Historial de becas" };

/**
 * «Historial de becas» (RF-18, HU-18.1) para coordinación y Dirección: busca por cédula, programa o periodo (uno a la
 * vez, guardado en la URL). Otro rol no ve el buscador ni consulta (HU-18.1 Escenarios 8, 9 y 12).
 */
export default async function HistorialBecasPage({
  searchParams,
}: {
  searchParams: Promise<{ cedula?: string; programaId?: string; periodo?: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [params, listaPeriodos] = await Promise.all([searchParams, cargarListaPeriodosServidor()]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  if (!puedeUsarHistorial(usuario.roles)) {
    return (
      <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Historial de becas">
        <Aviso tono="peligro">{HISTORIAL_SIN_ACCESO}</Aviso>
      </FranjaEstado>
    );
  }

  const criterio = criterioDesdeParams(params);
  const [programas, resultado] = await Promise.all([
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
    criterio
      ? obtenerDelServicio<HistorialBecasResponse>(
          `/api/v1/becas/historial${consultaCriterio(criterio)}`,
          "No se pudo consultar el historial de becas."
        )
      : null,
  ]);

  return (
    <HistorialBecasVista
      key={criterio ? consultaCriterio(criterio) : "sin-criterio"}
      usuario={usuario}
      periodoActual={periodoActual}
      criterio={criterio}
      programas={programas.ok ? programas.datos.map((p) => ({ id: p.id, nombre: p.nombre })) : []}
      errorProgramas={programas.ok ? null : programas.mensaje}
      periodos={(listaPeriodos?.periodos ?? []).map((p) => p.codigo)}
      resultado={resultado}
    />
  );
}
