import type { Metadata } from "next";
import { notFound, redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { EvaluarReporteVista } from "@/components/permanencia/EvaluarReporteVista";
import { Aviso } from "@/components/ui/Aviso";
import { BECARIO_SIN_NOMBRE, PROGRAMA_SIN_NOMBRE } from "@/lib/permanencia/bandeja";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";
import type { ReporteParaEvaluarDto } from "@/lib/contratos/s5-permanencia";

export const metadata: Metadata = { title: "Evaluar reporte" };

/**
 * Evaluar un reporte académico (RF-25 · HU-25.1 pasos 5 a 8). S5 da el reporte con las condiciones vigentes del
 * programa; un reporte de un programa ajeno no existe (404, E10). El resumen de la beca de S4 da el nombre del becario y
 * el programa (hueco 5 del design).
 */
export default async function EvaluarReportePage({ params }: { params: Promise<{ reporteId: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const { reporteId } = await params;

  const [listaPeriodos, datos] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<ReporteParaEvaluarDto>(
      `/api/v1/reportes-academicos/${encodeURIComponent(reporteId)}/evaluacion-cumplimiento`,
      "No se pudo consultar el reporte académico."
    ),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  if (!datos.ok && datos.status === 404) {
    notFound();
  }
  if (!datos.ok) {
    return (
      <FranjaEstado tono="proceso" usuario={usuario} periodoActual={periodoActual} titulo="Evaluar reporte">
        <Aviso tono={datos.status === 403 ? "info" : "peligro"}>{datos.mensaje}</Aviso>
      </FranjaEstado>
    );
  }

  const beca = await obtenerDelServicio<ResumenBecaDto>(
    `/api/v1/becas/${encodeURIComponent(datos.datos.reporte.becaId)}`,
    "No se pudo consultar la beca."
  );
  const becario = (beca.ok && beca.datos.nombreTitular) || BECARIO_SIN_NOMBRE;
  const programa = (beca.ok && beca.datos.nombrePrograma) || PROGRAMA_SIN_NOMBRE;

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Evaluar reporte"
      subtitulo={`${becario} · ${programa} · periodo ${datos.datos.reporte.codigoPeriodo}`}
    >
      <EvaluarReporteVista reporteId={reporteId} datos={datos.datos} becario={becario} programa={programa} />
    </FranjaEstado>
  );
}
