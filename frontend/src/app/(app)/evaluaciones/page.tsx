import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Estado } from "@/components/ui/Estado";
import { PeriodosEvaluacion } from "@/components/evaluaciones/Puntuaciones";
import { BandejaEvaluacion } from "@/components/evaluaciones/BandejaEvaluacion";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { llamarBackendDesdeBff } from "@/lib/bff/proxy";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import { perfilEvaluacion } from "@/lib/evaluaciones";

export const metadata: Metadata = { title: "Evaluación y conflictos" };

async function cargarMapaProgramas(): Promise<Record<string, string>> {
  try {
    const resp = await llamarBackendDesdeBff({ ruta: "/api/v1/programas" });
    if (!resp.ok || !resp.bodyText) return {};
    const lista = JSON.parse(resp.bodyText) as ProgramaResumenDto[];
    return Object.fromEntries(lista.map((p) => [p.id, p.nombre]));
  } catch {
    return {};
  }
}

export default async function EvaluacionesPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) redirect("/login");

  const usuario = extraerUsuarioPublico(sesion);

  if (
    sesion.segundoFactorVerificado &&
    sesion.roles.includes("DIRECCION") &&
    sesion.permisos.includes("periodos.gestionar")
  ) {
    const [r, listaPeriodos, nombresProgramas] = await Promise.all([
      llamarBackendDesdeBff({ ruta: "/api/v1/evaluaciones/periodos" }),
      cargarListaPeriodosServidor(),
      cargarMapaProgramas(),
    ]);
    const periodos = r.ok && r.bodyText ? JSON.parse(r.bodyText) : null;
    const cantidad = Array.isArray(periodos) ? periodos.length : 0;

    return (
      <FranjaEstado
        tono="proceso"
        usuario={usuario}
        periodoActual={listaPeriodos?.periodoActual ?? null}
        titulo="Periodos de evaluación"
        estadoBadge={<Estado texto={`${cantidad} ciclo(s)`} tono="info" />}
        subtitulo="Abre la etapa de evaluación por comité de cada convocatoria y bloquea la versión aplicable de su rúbrica (RF-07, R16)."
      >
        <PeriodosEvaluacion inicial={periodos} nombresProgramas={nombresProgramas} />
      </FranjaEstado>
    );
  }

  const perfil = perfilEvaluacion(sesion);
  if (!perfil) redirect("/inicio");

  const esCoordinador = perfil === "coordinador";
  const [respuesta, listaPeriodos, nombresProgramas] = await Promise.all([
    llamarBackendDesdeBff({ ruta: "/api/v1/evaluaciones/casos" }),
    cargarListaPeriodosServidor(),
    esCoordinador ? cargarMapaProgramas() : Promise.resolve({} as Record<string, string>),
  ]);
  const casos = respuesta.ok && respuesta.bodyText ? JSON.parse(respuesta.bodyText) : null;

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo={esCoordinador ? "Evaluación y selección" : "Mis evaluaciones"}
      subtitulo={
        esCoordinador
          ? "Asigna evaluadores del comité por postulación, gestiona reemplazos por conflicto de interés y consolida el ranking del ciclo."
          : "Registra tus puntuaciones de forma confidencial o declara conflictos de interés sobre los expedientes asignados."
      }
    >
      <BandejaEvaluacion
        coordinador={esCoordinador}
        inicial={casos}
        nombresProgramas={nombresProgramas}
      />
    </FranjaEstado>
  );
}
