import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { llamarBackendDesdeBff } from "@/lib/bff/proxy";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import { puedeVerPanel } from "@/lib/indicadores";
import { PanelDireccion } from "./PanelDireccion";

export const metadata: Metadata = {
  title: "Indicadores de gestión",
};

export default async function IndicadoresPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) redirect("/login");

  const [listaPeriodos, respProgramas] = await Promise.all([
    cargarListaPeriodosServidor(),
    llamarBackendDesdeBff({ ruta: "/api/v1/programas" }),
  ]);

  let nombresProgramas: Record<string, string> = {};
  if (respProgramas.ok && respProgramas.bodyText) {
    try {
      const programas = JSON.parse(respProgramas.bodyText) as ProgramaResumenDto[];
      nombresProgramas = Object.fromEntries(programas.map((p) => [p.id, p.nombre]));
    } catch {
      nombresProgramas = {};
    }
  }

  const usuario = extraerUsuarioPublico(sesion);

  return (
    <FranjaEstado
      tono="inicio"
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo="Indicadores de gestión"
      subtitulo="Monitoreo institucional en tiempo real de convocatorias, adjudicaciones, ejecución presupuestaria y permanencia (RF-40)."
    >
      {!puedeVerPanel(sesion) ? (
        <Aviso tono="peligro">Acceso reservado a Dirección.</Aviso>
      ) : (
        <PanelDireccion nombresProgramas={nombresProgramas} />
      )}
    </FranjaEstado>
  );
}
