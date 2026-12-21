import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { EnlaceBoton } from "@/components/renovacion/EnlaceBoton";
import { FiltrosSolicitudes } from "@/components/renovacion/FiltrosSolicitudes";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { ListaSolicitudesRenovacionDto } from "@/lib/contratos/s4-renovacion";
import {
  consultaSolicitudes,
  filaSolicitud,
  mensajeSinSolicitudes,
  normalizarFiltroEstado,
  normalizarFiltroPrograma,
  opcionesProgramas,
  type FilaSolicitud,
} from "@/lib/renovacion/solicitudes";

export const metadata: Metadata = { title: "Renovaciones" };

/**
 * Bandeja de solicitudes de renovación del coordinador (HU-26.2 paso 1): por defecto las pendientes de sus programas.
 * S4 autoriza: otro rol ve el mensaje del `403` sin datos (HU-26.2 Escenario 9).
 */
export default async function RenovacionesPage({
  searchParams,
}: {
  searchParams: Promise<{ programa?: string; estado?: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const asignados = usuario.programasAsignados ?? [];
  const params = await searchParams;
  const filtro = {
    estado: normalizarFiltroEstado(params.estado),
    programaId: normalizarFiltroPrograma(params.programa, asignados),
  };

  const [listaPeriodos, solicitudes, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<ListaSolicitudesRenovacionDto>(
      `/api/v1/becas/renovaciones/solicitudes${consultaSolicitudes(filtro)}`,
      "No se pudo consultar las solicitudes de renovación."
    ),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
  ]);

  const nombres = new Map((programas.ok ? programas.datos : []).map((p) => [p.id, p.nombre]));
  const filas: FilaSolicitud[] = solicitudes.ok ? solicitudes.datos.items.map((s) => filaSolicitud(s, nombres)) : [];

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo="Renovaciones"
      subtitulo="Solicitudes de renovación de tus programas, con la última evaluación de cumplimiento del becario."
      acciones={
        <EnlaceBoton href="/renovaciones/ventanas" variante="secundarioSobreColor">
          Ventanas de renovación
        </EnlaceBoton>
      }
    >
      {!solicitudes.ok ? (
        <Aviso tono={solicitudes.status === 403 || solicitudes.status === 404 ? "info" : "peligro"}>{solicitudes.mensaje}</Aviso>
      ) : (
        <div className="flex flex-col gap-8">
          {asignados.length > 0 ? (
            <FiltrosSolicitudes
              programas={opcionesProgramas(programas.ok ? programas.datos : [], asignados)}
              programa={filtro.programaId}
              estado={filtro.estado}
            />
          ) : null}
          <SeccionPanel titulo="Solicitudes">
            <TablaResponsive
              titulo="Solicitudes de renovación"
              filas={filas}
              claveFila={(f) => f.id}
              vacio={mensajeSinSolicitudes(filtro, asignados.length === 0)}
              columnas={[
                { id: "becario", encabezado: "Becario", principal: true, celda: (f) => f.becario },
                { id: "programa", encabezado: "Programa", anchoRem: 11, celda: (f) => f.programa },
                { id: "periodo", encabezado: "Periodo", anchoRem: 6, celda: (f) => f.periodo },
                { id: "monto", encabezado: "Monto", anchoRem: 7, alineacion: "fin", celda: (f) => f.monto },
                { id: "solicitada", encabezado: "Solicitada", anchoRem: 10, celda: (f) => f.solicitada },
                { id: "evaluacion", encabezado: "Evaluación", anchoRem: 10, celda: (f) => <Estado {...f.evaluacion} /> },
                { id: "estado", encabezado: "Estado", anchoRem: 8, celda: (f) => <Estado {...f.estado} /> },
              ]}
              acciones={(f) => (
                <EnlaceBoton href={f.href} variante="terciario">
                  Revisar
                </EnlaceBoton>
              )}
            />
          </SeccionPanel>
        </div>
      )}
    </FranjaEstado>
  );
}
