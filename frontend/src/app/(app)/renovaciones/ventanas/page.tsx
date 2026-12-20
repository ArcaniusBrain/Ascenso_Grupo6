import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { EnlaceBoton } from "@/components/renovacion/EnlaceBoton";
import {
  BecasSinSolicitudVista,
  DatosVentana,
  FormularioVentana,
  SelectorVentana,
} from "@/components/renovacion/VentanasRenovacionVista";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { BecasSinSolicitudDto, VentanaRenovacionDto } from "@/lib/contratos/s4-renovacion";
import { normalizarFiltroPrograma, opcionesProgramas, SIN_PROGRAMAS } from "@/lib/renovacion/solicitudes";

export const metadata: Metadata = { title: "Ventanas de renovación" };

/**
 * Ventanas de renovación del coordinador (HU-26.1 pasos 1 a 4, FA-2) y becas sin solicitud de cada ventana con la
 * excepción del programa (HU-26.2 pasos 6 a 8). Solo se ofrecen los programas asignados; S4 vuelve a autorizar.
 */
export default async function VentanasRenovacionPage({
  searchParams,
}: {
  searchParams: Promise<{ programa?: string; periodo?: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const asignados = usuario.programasAsignados ?? [];
  const params = await searchParams;

  const [listaPeriodos, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
  ]);
  const periodos = (listaPeriodos?.periodos ?? []).map((p) => ({ valor: p.codigo, etiqueta: p.codigo }));
  const programa = normalizarFiltroPrograma(params.programa, asignados) ?? (asignados.length === 1 ? asignados[0] : null);
  const periodo = params.periodo && periodos.some((p) => p.valor === params.periodo) ? params.periodo : null;

  const ventana =
    programa && periodo
      ? await obtenerDelServicio<VentanaRenovacionDto>(
          `/api/v1/becas/renovaciones/ventanas?${new URLSearchParams({ programaId: programa, codigoPeriodo: periodo }).toString()}`,
          "No se pudo consultar la ventana de renovación."
        )
      : null;
  const becasSinSolicitud = ventana?.ok
    ? await obtenerDelServicio<BecasSinSolicitudDto>(
        `/api/v1/becas/renovaciones/ventanas/${encodeURIComponent(ventana.datos.ventanaId)}/becas-sin-solicitud`,
        "No se pudo consultar las becas sin solicitud."
      )
    : null;

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo="Ventanas de renovación"
      subtitulo="Define cuándo pueden solicitar la renovación los becarios de tus programas y revisa quién no la solicitó."
      acciones={
        <EnlaceBoton href="/renovaciones" variante="secundarioSobreColor">
          Solicitudes de renovación
        </EnlaceBoton>
      }
    >
      <div className="flex flex-col gap-12">
        {asignados.length === 0 ? (
          <Aviso tono="info">{SIN_PROGRAMAS}</Aviso>
        ) : (
          <SelectorVentana
            programas={opcionesProgramas(programas.ok ? programas.datos : [], asignados)}
            periodos={periodos}
            programa={programa}
            periodo={periodo}
          />
        )}
        {!programas.ok ? <Aviso tono="peligro">{programas.mensaje}</Aviso> : null}
        {asignados.length > 0 && periodos.length === 0 ? (
          <Aviso tono="alerta">No se pudo cargar el calendario académico. Intenta de nuevo más tarde.</Aviso>
        ) : null}

        {/* Sin ventana para ese programa y periodo (404 de S4): se ofrece definirla (HU-26.1 FA-2). */}
        {ventana && !ventana.ok && ventana.status === 404 && programa && periodo ? (
          <FormularioVentana key={`${programa}-${periodo}`} programaId={programa} codigoPeriodo={periodo} />
        ) : null}
        {ventana && !ventana.ok && ventana.status !== 404 ? (
          <Aviso tono={ventana.status === 403 ? "info" : "peligro"}>{ventana.mensaje}</Aviso>
        ) : null}

        {ventana?.ok ? <DatosVentana ventana={ventana.datos} /> : null}
        {becasSinSolicitud && !becasSinSolicitud.ok ? (
          <Aviso tono={becasSinSolicitud.status === 403 || becasSinSolicitud.status === 404 ? "info" : "peligro"}>
            {becasSinSolicitud.mensaje}
          </Aviso>
        ) : null}
        {becasSinSolicitud?.ok ? <BecasSinSolicitudVista datos={becasSinSolicitud.datos} /> : null}
      </div>
    </FranjaEstado>
  );
}
