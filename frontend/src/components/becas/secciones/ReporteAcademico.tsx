import { redirect } from "next/navigation";
import { RegistroReporteAcademico } from "@/components/reportes-academicos/RegistroReporteAcademico";
import { TablaReportesAcademicos } from "@/components/reportes-academicos/TablaReportesAcademicos";
import { Aviso } from "@/components/ui/Aviso";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { ReporteAcademicoDto } from "@/lib/contratos/s5-reportes-academicos";
import { reaccionarAError } from "@/lib/reportes-academicos/respuestas";

/**
 * Pestaña «Reporte académico» de «Mi beca» (Figma 09, RF-24 · HU-24.1): los reportes de la beca con su origen y si
 * fueron tardíos. El becario entrega uno nuevo; el coordinador del programa solo los ve. S5 decide el acceso: una beca
 * ajena responde 404 y no se muestra ningún dato (HU-24.1 E4).
 *
 * «Entregar reporte académico» es secundario: la única acción primaria de «Mi beca» la lleva el aviso de la franja,
 * que se ve en todas las pestañas (design §10 de la base; design D3, riesgo «la pestaña depende de la base»).
 */
export async function ReporteAcademicoSeccion({ ctx }: { ctx: ContextoSeccion }) {
  const { beca, usuario } = ctx;
  const esBecario = usuario.roles.some((r) => r.toUpperCase() === "BECARIO");

  const [reportes, periodos] = await Promise.all([
    obtenerDelServicio<ReporteAcademicoDto[]>(
      `/api/v1/reportes-academicos?becaId=${encodeURIComponent(beca.becaId)}`,
      "No se pudieron consultar los reportes académicos."
    ),
    esBecario
      ? obtenerDelServicio<string[]>("/api/v1/seguimiento/periodos", "No se pudieron consultar los periodos académicos.")
      : null,
  ]);

  if (!reportes.ok) {
    const reaccion = reaccionarAError(reportes);
    if (reaccion.tipo === "iniciarSesion") {
      redirect("/login");
    }
    return (
      <SeccionPanel titulo="Reporte académico">
        <Aviso tono={reaccion.tipo === "sinDatos" ? "info" : "peligro"} className="mt-4">
          {reaccion.mensaje}
        </Aviso>
      </SeccionPanel>
    );
  }

  return (
    <SeccionPanel titulo="Reportes entregados">
      {esBecario ? (
        periodos?.ok ? (
          <RegistroReporteAcademico
            becaId={beca.becaId}
            periodos={periodos.datos}
            etiqueta="Entregar reporte académico"
            variante="secundario"
          />
        ) : (
          <Aviso tono="peligro" className="my-4">
            {periodos?.mensaje ?? "No se pudieron consultar los periodos académicos."}
          </Aviso>
        )
      ) : null}
      <TablaReportesAcademicos reportes={reportes.datos} />
    </SeccionPanel>
  );
}
