import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { BandejaPostulacionesCoordinador } from "@/components/postulaciones/BandejaPostulacionesCoordinador";
import { BandejaPostulacionesPostulante } from "@/components/postulaciones/BandejaPostulacionesPostulante";
import { Aviso } from "@/components/ui/Aviso";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { SIN_PROGRAMAS } from "@/lib/becas/presentacion";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ProgramaResumenDto, UniversidadResumenDto } from "@/lib/contratos/s2";
import {
  rutaListarCiclos,
  rutaListarPostulaciones,
  type ListaCiclosDto,
  type ListaRetirosCicloDto,
  type PerfilPostulanteDto,
  type PostulacionDto,
} from "@/lib/contratos/s3";

export const dynamic = "force-dynamic";
export const metadata: Metadata = { title: "Postulaciones" };

const POSTULACIONES_SIN_ACCESO = "Tu rol no tiene acceso a la bandeja de postulaciones.";

export default async function PostulacionesPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const roles = usuario.roles.map((r) => r.toUpperCase());

  if (roles.includes("COORDINADOR")) {
    const asignados = usuario.programasAsignados ?? [];
    const listaPeriodos = await cargarListaPeriodosServidor();
    const periodoActual = listaPeriodos?.periodoActual ?? null;

    if (asignados.length === 0) {
      return (
        <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Postulaciones">
          <Aviso tono="info">{SIN_PROGRAMAS}</Aviso>
        </FranjaEstado>
      );
    }

    const [resCiclos, resProgramas, resUniversidades] = await Promise.all([
      obtenerDelServicio<ListaCiclosDto>(
        rutaListarCiclos({ soloPublicados: false }),
        "No se pudo consultar los ciclos de tus programas."
      ),
      obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
      obtenerDelServicio<UniversidadResumenDto[]>(
        "/api/v1/universidades",
        "No se pudo consultar las universidades aliadas."
      ),
    ]);

    const ciclos = resCiclos.ok ? resCiclos.datos.ciclos : [];
    const cicloInicialId = ciclos.length > 0 ? ciclos[0].id : null;

    // Solo consultamos postulaciones y retiros cuando existe al menos un ciclo creado.
    const [resPostulaciones, resRetiros] = cicloInicialId
      ? await Promise.all([
          obtenerDelServicio<PostulacionDto[]>(
            rutaListarPostulaciones(cicloInicialId),
            "No se pudo consultar las postulaciones del ciclo."
          ),
          obtenerDelServicio<ListaRetirosCicloDto>(
            `/api/v1/ciclos/${encodeURIComponent(cicloInicialId)}/retiros`,
            "No se pudo consultar los retiros del ciclo."
          ),
        ])
      : [null, null];

    const errorInicial = !resCiclos.ok
      ? resCiclos.mensaje
      : resPostulaciones && !resPostulaciones.ok
        ? resPostulaciones.mensaje
        : resRetiros && !resRetiros.ok
          ? resRetiros.mensaje
          : null;

    return (
      <BandejaPostulacionesCoordinador
        usuario={usuario}
        periodoActual={periodoActual}
        ciclos={ciclos}
        cicloInicialId={cicloInicialId}
        postulacionesIniciales={resPostulaciones?.ok ? resPostulaciones.datos : []}
        retirosIniciales={resRetiros?.ok ? resRetiros.datos : null}
        programas={resProgramas.ok ? resProgramas.datos : []}
        universidades={resUniversidades.ok ? resUniversidades.datos : []}
        errorInicial={errorInicial}
      />
    );
  }

  if (roles.includes("POSTULANTE")) {
    const [resPostulaciones, resPerfil, resProgramas] = await Promise.all([
      obtenerDelServicio<PostulacionDto[]>(
        rutaListarPostulaciones(),
        "No se pudo consultar tus postulaciones."
      ),
      obtenerDelServicio<PerfilPostulanteDto>(
        "/api/v1/postulantes/mi-perfil",
        "No se pudo consultar tu perfil."
      ),
      obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
    ]);

    return (
      <BandejaPostulacionesPostulante
        usuario={usuario}
        postulaciones={resPostulaciones.ok ? resPostulaciones.datos : []}
        perfil={resPerfil.ok ? resPerfil.datos : null}
        programas={resProgramas.ok ? resProgramas.datos : []}
        errorInicial={resPostulaciones.ok ? null : resPostulaciones.mensaje}
      />
    );
  }

  return (
    <FranjaEstado usuario={usuario} titulo="Postulaciones">
      <Aviso tono="peligro">{POSTULACIONES_SIN_ACCESO}</Aviso>
    </FranjaEstado>
  );
}
