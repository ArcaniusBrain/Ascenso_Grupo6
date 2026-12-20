import type { Metadata } from "next";
import type { ReactNode } from "react";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { RegistroReporteAcademico } from "@/components/reportes-academicos/RegistroReporteAcademico";
import { TablaReportesAcademicos } from "@/components/reportes-academicos/TablaReportesAcademicos";
import { Aviso } from "@/components/ui/Aviso";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import type { ReporteAcademicoDto } from "@/lib/contratos/s5-reportes-academicos";
import { filaBecario } from "@/lib/reportes-academicos/presentacion";
import { reaccionarAError } from "@/lib/reportes-academicos/respuestas";
import { cargarContextoUniversidad } from "@/lib/reportes-academicos/servidor";

export const metadata: Metadata = { title: "Reportes del becario" };

/**
 * Detalle de un becario para el enlace (RF-24 · HU-24.2 E1, E3, E5 y E6; design D5): datos de la beca, código de
 * estudiante y reportes, con el único primario «Registrar reporte académico». Una beca que no está en la lista del
 * enlace (de otra universidad) no existe para él (HU-24.2 E3).
 */
export default async function BecarioUniversidadPage({ params }: { params: Promise<{ becaId: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const { becaId } = await params;

  const [listaPeriodos, contexto] = await Promise.all([
    cargarListaPeriodosServidor(),
    cargarContextoUniversidad(usuario.universidadId),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  const franja = (titulo: string, contenido: ReactNode) => (
    <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo={titulo}>
      <div className="flex flex-col gap-12">
        <Link
          href="/mi-universidad"
          className="ascenso-focus -mb-6 self-start text-cuerpo font-semibold text-[var(--color-text-brand)] hover:underline"
        >
          Volver a los becarios
        </Link>
        {contenido}
      </div>
    </FranjaEstado>
  );

  if (!contexto.becarios.ok) {
    const reaccion = reaccionarAError(contexto.becarios);
    if (reaccion.tipo === "iniciarSesion") {
      redirect("/login");
    }
    return franja("Becario", <Aviso tono="peligro">{reaccion.mensaje}</Aviso>);
  }

  const beca = contexto.becarios.datos.find((b) => b.becaId === becaId);
  if (!beca) {
    notFound();
  }
  const fila = filaBecario(beca, contexto.programas);

  const [reportes, periodos] = await Promise.all([
    obtenerDelServicio<ReporteAcademicoDto[]>(
      `/api/v1/reportes-academicos?becaId=${encodeURIComponent(becaId)}`,
      "No se pudieron consultar los reportes académicos."
    ),
    obtenerDelServicio<string[]>("/api/v1/seguimiento/periodos", "No se pudieron consultar los periodos académicos."),
  ]);

  if (!reportes.ok) {
    const reaccion = reaccionarAError(reportes);
    if (reaccion.tipo === "iniciarSesion") {
      redirect("/login");
    }
    if (reaccion.tipo === "sinDatos") {
      notFound();
    }
    return franja(fila.nombre, <Aviso tono="peligro">{reaccion.mensaje}</Aviso>);
  }

  return franja(
    fila.nombre,
    <>
      <SeccionPanel titulo="Datos de la beca">
        <FilaDato conBorde etiqueta="Universidad" valor={contexto.nombreUniversidad ?? "Tu universidad"} />
        <FilaDato conBorde etiqueta="Programa" valor={fila.programa} />
        <FilaDato conBorde etiqueta="Periodo de la beca" valor={fila.periodo} />
        <FilaDato etiqueta="Código de estudiante" valor={fila.codigo} />
      </SeccionPanel>

      <SeccionPanel titulo="Reportes académicos">
        {periodos.ok ? (
          <RegistroReporteAcademico becaId={becaId} periodos={periodos.datos} etiqueta="Registrar reporte académico" />
        ) : (
          <Aviso tono="peligro" className="my-4">
            {periodos.mensaje}
          </Aviso>
        )}
        <TablaReportesAcademicos reportes={reportes.datos} />
      </SeccionPanel>
    </>
  );
}
