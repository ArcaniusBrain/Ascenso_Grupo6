import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { BandejaPausas } from "@/components/pausas/BandejaPausas";
import type { BecaEnPausa, SolicitudPausaPendiente } from "@/lib/contratos/s4-pausas";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import { fechaNegocio, filasEnPausa, filasPendientes, mapaProgramas } from "@/lib/pausas/bandeja";
import { datosOMensaje } from "@/lib/pausas/errores";

export const metadata: Metadata = { title: "Pausas" };

/**
 * Bandeja «Pausas» del coordinador (RF-27; design D3 de `mostrar-pausa`): solicitudes pendientes y becas en pausa de
 * sus programas. Quien no es coordinador recibe el acceso denegado de S4, sin datos.
 */
export default async function PausasPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);

  const [listaPeriodos, pendientes, vigentes, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    obtenerDelServicio<SolicitudPausaPendiente[]>("/api/v1/becas/pausas/pendientes", "No se pudo consultar las solicitudes de pausa."),
    obtenerDelServicio<BecaEnPausa[]>("/api/v1/becas/pausas/vigentes", "No se pudo consultar las becas en pausa."),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
  ]);

  // Un 403 de S4 (rol sin acceso o sin programas asignados) deja la vista sin datos, con su mensaje tal cual.
  const denegado = [pendientes, vigentes].find((r) => !r.ok && r.status === 403);
  const pend = datosOMensaje(pendientes);
  const vig = datosOMensaje(vigentes);
  // Si S2 falla, la columna Programa muestra el identificador corto y la bandeja sigue funcionando.
  const mapa = mapaProgramas(programas.ok ? programas.datos : null);
  const hoy = fechaNegocio(new Date());

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo="Pausas"
      subtitulo="Solicitudes de pausa de tus programas y becas en pausa que puedes reactivar."
    >
      {denegado && !denegado.ok ? (
        <Aviso tono="peligro">{denegado.mensaje}</Aviso>
      ) : (
        <BandejaPausas
          pendientes={pend.datos ? filasPendientes(pend.datos, mapa) : []}
          mensajePendientes={pend.mensaje}
          enPausa={vig.datos ? filasEnPausa(vig.datos, mapa, hoy) : []}
          mensajeEnPausa={vig.mensaje}
        />
      )}
    </FranjaEstado>
  );
}
