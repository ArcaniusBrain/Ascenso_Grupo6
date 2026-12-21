import type { Metadata } from "next";
import type { ReactNode } from "react";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { SeguimientoCoordinadorVista } from "@/components/reportes-academicos/SeguimientoCoordinadorVista";
import { Aviso } from "@/components/ui/Aviso";
import { SIN_PROGRAMAS } from "@/lib/becas/presentacion";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { AlertaEntregaTardiaDto, AlertaMatriculaNoReconocidaDto } from "@/lib/contratos/s5-reportes-academicos";
import { nombrePrograma, mapaProgramas } from "@/lib/reportes-academicos/presentacion";
import { reaccionarAError } from "@/lib/reportes-academicos/respuestas";

export const metadata: Metadata = { title: "Seguimiento académico" };

/**
 * Seguimiento académico del coordinador (RF-24 · HU-24.1, HU-24.3; design D4). Los programas de S2 se filtran con los
 * asignados en la sesión solo para mostrarlos: S5 vuelve a autorizar cada consulta y un 403 se muestra sin datos.
 */
export default async function SeguimientoAcademicoPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);

  const [listaPeriodos, periodos, programas, tardias, matricula] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<string[]>("/api/v1/seguimiento/periodos", "No se pudieron consultar los periodos académicos."),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudieron consultar los programas."),
    obtenerDelServicio<AlertaEntregaTardiaDto[]>("/api/v1/seguimiento/alertas-entrega-tardia", "No se pudieron consultar las alertas."),
    obtenerDelServicio<AlertaMatriculaNoReconocidaDto[]>(
      "/api/v1/seguimiento/alertas-matricula-no-reconocida",
      "No se pudieron consultar las alertas."
    ),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  const franja = (contenido: ReactNode) => (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Seguimiento académico"
      subtitulo="Fecha límite de reportes y alertas de los programas que coordinas."
    >
      {contenido}
    </FranjaEstado>
  );

  // S5 decide el acceso: otro rol recibe 403 y no ve ningún dato.
  const primerFallo = [tardias, matricula, periodos].find((r) => !r.ok);
  if (primerFallo && !primerFallo.ok) {
    const reaccion = reaccionarAError(primerFallo);
    if (reaccion.tipo === "iniciarSesion") {
      redirect("/login");
    }
    return franja(<Aviso tono="peligro">{reaccion.mensaje}</Aviso>);
  }

  const asignados = usuario.programasAsignados ?? [];
  if (asignados.length === 0) {
    return franja(<Aviso tono="info">{SIN_PROGRAMAS}</Aviso>);
  }

  // Si S2 no responde, los programas se muestran con un identificador corto y la página no falla.
  const nombres = mapaProgramas(programas.ok ? programas.datos : null);
  const propios = asignados.map((id) => ({ id, nombre: nombrePrograma(id, nombres) }));
  const listaPeriodosS5 = periodos.ok ? periodos.datos : [];
  const periodoInicial =
    periodoActual && listaPeriodosS5.includes(periodoActual) ? periodoActual : (listaPeriodosS5[listaPeriodosS5.length - 1] ?? "");

  return franja(
    <SeguimientoCoordinadorVista
      programas={propios}
      periodos={listaPeriodosS5}
      periodoInicial={periodoInicial}
      alertasTardias={tardias.ok ? tardias.datos : []}
      alertasMatricula={matricula.ok ? matricula.datos : []}
    />
  );
}
