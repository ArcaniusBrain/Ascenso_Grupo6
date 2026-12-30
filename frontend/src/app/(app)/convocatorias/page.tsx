import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { ListaConvocatoriasLectura } from "@/components/convocatorias/ListaConvocatoriasLectura";
import { VistaConvocatoriasCoordinador } from "@/components/convocatorias/VistaConvocatoriasCoordinador";
import { VistaConvocatoriasPostulante } from "@/components/convocatorias/VistaConvocatoriasPostulante";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { SIN_PROGRAMAS } from "@/lib/becas/presentacion";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ProgramaResumenDto, UniversidadResumenDto } from "@/lib/contratos/s2";
import {
  rutaListarCiclos,
  rutaVentanaCiclo,
  type ListaCiclosDto,
  type PerfilPostulanteDto,
  type VentanaCicloDto,
} from "@/lib/contratos/s3";

export const dynamic = "force-dynamic";
export const metadata: Metadata = { title: "Convocatorias" };

const CONVOCATORIAS_SIN_ACCESO = "Tu rol no tiene acceso a la sección de convocatorias.";

export default async function ConvocatoriasPage() {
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
        <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Convocatorias">
          <Aviso tono="info">{SIN_PROGRAMAS}</Aviso>
        </FranjaEstado>
      );
    }

    const [resCiclos, resProgramas, resUniversidades] = await Promise.all([
      obtenerDelServicio<ListaCiclosDto>(
        rutaListarCiclos({ soloPublicados: false }),
        "No se pudo consultar los ciclos de postulación."
      ),
      obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
      obtenerDelServicio<UniversidadResumenDto[]>(
        "/api/v1/universidades",
        "No se pudo consultar las universidades aliadas."
      ),
    ]);

    const mapaProgramas = new Map(resProgramas.ok ? resProgramas.datos.map((p) => [p.id, p.nombre]) : []);
    const programasCoordinador = asignados.map((id) => ({
      id,
      nombre: mapaProgramas.get(id) ?? "Programa asignado",
    }));
    const periodos = listaPeriodos?.periodos.map((p) => p.codigo) ?? [];

    return (
      <VistaConvocatoriasCoordinador
        usuario={usuario}
        periodoActual={periodoActual}
        ciclosIniciales={resCiclos.ok ? resCiclos.datos.ciclos : []}
        programas={programasCoordinador}
        periodos={periodos}
        universidades={resUniversidades.ok ? resUniversidades.datos : []}
        errorInicial={resCiclos.ok ? null : resCiclos.mensaje}
      />
    );
  }

  if (roles.includes("POSTULANTE")) {
    const [resCiclos, resProgramas, resPerfil] = await Promise.all([
      obtenerDelServicio<ListaCiclosDto>(
        rutaListarCiclos({ soloPublicados: true }),
        "No se pudo consultar las convocatorias publicadas."
      ),
      obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
      obtenerDelServicio<PerfilPostulanteDto>(
        "/api/v1/postulantes/mi-perfil",
        "No se pudo consultar tu perfil."
      ),
    ]);

    const ciclos = resCiclos.ok ? resCiclos.datos.ciclos : [];
    const perfil = resPerfil.ok ? resPerfil.datos : null;
    const universidadId = perfil?.universidadId ?? usuario.universidadId ?? null;

    const ventanasRespuestas = await Promise.all(
      ciclos.map(async (ciclo) => {
        const res = await obtenerDelServicio<VentanaCicloDto>(
          rutaVentanaCiclo(ciclo.id, universidadId),
          "No se pudo consultar la ventana."
        );
        return [ciclo.id, res.ok ? res.datos : null] as const;
      })
    );
    const ventanasPorCiclo = Object.fromEntries(ventanasRespuestas);

    return (
      <VistaConvocatoriasPostulante
        usuario={usuario}
        periodoActual={null}
        ciclos={ciclos}
        mensajeLista={resCiclos.ok ? resCiclos.datos.mensaje : null}
        ventanasPorCiclo={ventanasPorCiclo}
        programas={resProgramas.ok ? resProgramas.datos : []}
        perfil={perfil}
        errorInicial={resCiclos.ok ? null : resCiclos.mensaje}
      />
    );
  }

  if (roles.includes("DIRECCION") || roles.includes("COMITE")) {
    const [listaPeriodos, resCiclos, resProgramas] = await Promise.all([
      cargarListaPeriodosServidor(),
      obtenerDelServicio<ListaCiclosDto>(
        rutaListarCiclos({ soloPublicados: true }),
        "No se pudo consultar las convocatorias publicadas."
      ),
      obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
    ]);

    return (
      <ListaConvocatoriasLectura
        usuario={usuario}
        periodoActual={listaPeriodos?.periodoActual ?? null}
        ciclos={resCiclos.ok ? resCiclos.datos.ciclos : []}
        mensajeLista={resCiclos.ok ? resCiclos.datos.mensaje : null}
        programas={resProgramas.ok ? resProgramas.datos : []}
        errorInicial={resCiclos.ok ? null : resCiclos.mensaje}
      />
    );
  }

  return (
    <FranjaEstado usuario={usuario} periodoActual={null} titulo="Convocatorias">
      <Aviso tono="peligro">{CONVOCATORIAS_SIN_ACCESO}</Aviso>
    </FranjaEstado>
  );
}
