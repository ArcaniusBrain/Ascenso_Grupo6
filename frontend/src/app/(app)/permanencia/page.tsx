import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { BandejaPermanenciaVista } from "@/components/permanencia/BandejaPermanenciaVista";
import { SIN_PROGRAMAS } from "@/lib/becas/presentacion";
import { consultaPrograma, modeloBandeja, opcionesPrograma, programaFiltrado } from "@/lib/permanencia/bandeja";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { CasoPendienteConsecuenciaDto } from "@/lib/contratos/s4-permanencia";
import type { PendientesEvaluacionDto } from "@/lib/contratos/s5-permanencia";

export const metadata: Metadata = { title: "Permanencia" };

/**
 * Bandeja «Permanencia» del coordinador (RF-25 · HU-25.1 paso 4 y HU-25.2 pasos 1 y 2). S5 da los reportes por evaluar
 * y S4 los casos «No cumple» sin consecuencia, siempre limitados a los programas asignados (`X-Actor-Programas`); S2 da
 * los nombres de los programas.
 */
export default async function PermanenciaPage({ searchParams }: { searchParams: Promise<{ programa?: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const asignados = usuario.programasAsignados ?? [];
  const { programa } = await searchParams;
  const programaId = programaFiltrado(programa, asignados);
  const consulta = consultaPrograma(programaId);

  const [listaPeriodos, reportes, consecuencias, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<PendientesEvaluacionDto>(
      `/api/v1/seguimiento/evaluaciones-cumplimiento/pendientes${consulta}`,
      "No se pudo consultar los reportes por evaluar."
    ),
    obtenerDelServicio<CasoPendienteConsecuenciaDto[]>(
      `/api/v1/becas/consecuencias/pendientes${consulta}`,
      "No se pudo consultar las consecuencias por aplicar."
    ),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
  ]);

  const catalogo = programas.ok ? programas.datos.map((p) => ({ id: p.id, nombre: p.nombre })) : [];
  const esCoordinadorSinProgramas = usuario.roles.includes("COORDINADOR") && asignados.length === 0;
  const modelo = esCoordinadorSinProgramas
    ? ({ tipo: "accesoDenegado", mensaje: SIN_PROGRAMAS } as const)
    : modeloBandeja(reportes, consecuencias, catalogo);

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo="Permanencia"
      subtitulo="Reportes académicos por evaluar y consecuencias por aplicar de los programas que coordinas."
    >
      <BandejaPermanenciaVista modelo={modelo} opciones={opcionesPrograma(asignados, catalogo)} programaSeleccionado={programaId} />
    </FranjaEstado>
  );
}
