import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { BandejaOfertasCoordinador } from "@/components/ofertas/BandejaOfertasCoordinador";
import { MisOfertas } from "@/components/ofertas/MisOfertas";
import { SIN_PROGRAMAS } from "@/lib/becas/presentacion";
import type { ProgramaDetalleDto, ProgramaResumenDto } from "@/lib/contratos/s2";
import type { OfertaPropiaDto, PostulacionCandidataDto } from "@/lib/contratos/s4-ofertas";

export const metadata: Metadata = { title: "Ofertas" };

/** Texto de interfaz para los roles sin ofertas. */
const OFERTAS_SIN_ACCESO = "Tu rol no tiene ofertas que consultar.";

/**
 * «Ofertas» (RF-15, RF-16; design D1): la coordinación ve la bandeja de sus programas y genera ofertas; la persona
 * postulante o becaria ve sus ofertas. S4 decide el acceso.
 */
export default async function OfertasPage({ searchParams }: { searchParams: Promise<{ programa?: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const roles = usuario.roles.map((r) => r.toUpperCase());
  const [{ programa }, listaPeriodos] = await Promise.all([searchParams, cargarListaPeriodosServidor()]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  if (roles.includes("COORDINADOR")) {
    const asignados = usuario.programasAsignados ?? [];
    if (asignados.length === 0) {
      return (
        <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Ofertas">
          <Aviso tono="info">{SIN_PROGRAMAS}</Aviso>
        </FranjaEstado>
      );
    }
    // Con un solo programa se elige solo; con varios, el de `?programa=` si es uno de los suyos.
    const programaId = programa && asignados.includes(programa) ? programa : asignados.length === 1 ? asignados[0] : null;
    const [programas, candidatas, detallePrograma] = await Promise.all([
      obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
      programaId
        ? obtenerDelServicio<PostulacionCandidataDto[]>(
            `/api/v1/ofertas/candidatas?programaId=${encodeURIComponent(programaId)}`,
            "No se pudo consultar las postulaciones seleccionadas."
          )
        : null,
      programaId
        ? obtenerDelServicio<ProgramaDetalleDto>(
            `/api/v1/programas/${encodeURIComponent(programaId)}`,
            "No se pudo consultar el programa."
          )
        : null,
    ]);
    const nombres = new Map(programas.ok ? programas.datos.map((p) => [p.id, p.nombre]) : []);

    return (
      <BandejaOfertasCoordinador
        usuario={usuario}
        periodoActual={periodoActual}
        programas={asignados.map((id) => ({ id, nombre: nombres.get(id) ?? "Programa sin nombre registrado" }))}
        programaId={programaId}
        candidatas={candidatas?.ok ? candidatas.datos : []}
        errorCandidatas={candidatas && !candidatas.ok ? candidatas.mensaje : programas.ok ? null : programas.mensaje}
        programa={detallePrograma?.ok ? detallePrograma.datos : null}
        errorPrograma={detallePrograma && !detallePrograma.ok ? detallePrograma.mensaje : null}
      />
    );
  }

  if (roles.includes("POSTULANTE") || roles.includes("BECARIO")) {
    const ofertas = await obtenerDelServicio<OfertaPropiaDto[]>("/api/v1/ofertas/mias", "No se pudo consultar tus ofertas.");
    return (
      <MisOfertas
        usuario={usuario}
        periodoActual={periodoActual}
        ofertas={ofertas.ok ? ofertas.datos : []}
        error={ofertas.ok ? null : ofertas.mensaje}
      />
    );
  }

  return (
    <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Ofertas">
      <Aviso tono="peligro">{OFERTAS_SIN_ACCESO}</Aviso>
    </FranjaEstado>
  );
}
