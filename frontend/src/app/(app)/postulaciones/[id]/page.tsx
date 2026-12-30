import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { DetallePostulacion } from "@/components/postulaciones/DetallePostulacion";
import { Aviso } from "@/components/ui/Aviso";
import { clasesBoton } from "@/components/ui/Boton";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ProgramaResumenDto, UniversidadResumenDto } from "@/lib/contratos/s2";
import type { ListaDocumentosPostulacionDto, PostulacionDto } from "@/lib/contratos/s3";

export const dynamic = "force-dynamic";
export const metadata: Metadata = { title: "Detalle de postulación" };

export default async function DetallePostulacionPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const roles = usuario.roles.map((r) => r.toUpperCase());
  const esCoordinador = roles.includes("COORDINADOR");
  const esPostulante = roles.includes("POSTULANTE");
  const { id } = await params;

  const [listaPeriodos, resPostulacion, resDocumentos, resProgramas, resUniversidades] = await Promise.all([
    esCoordinador ? cargarListaPeriodosServidor() : Promise.resolve(null),
    obtenerDelServicio<PostulacionDto>(
      `/api/v1/postulaciones/${encodeURIComponent(id)}`,
      "No se pudo consultar el detalle de la postulación."
    ),
    obtenerDelServicio<ListaDocumentosPostulacionDto>(
      `/api/v1/postulaciones/${encodeURIComponent(id)}/documentos`,
      "No se pudo consultar los documentos de la postulación."
    ),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
    obtenerDelServicio<UniversidadResumenDto[]>(
      "/api/v1/universidades",
      "No se pudo consultar las universidades."
    ),
  ]);

  const periodoActual = listaPeriodos?.periodoActual ?? null;

  if (!resPostulacion.ok) {
    return (
      <FranjaEstado
        usuario={usuario}
        periodoActual={periodoActual}
        titulo="Detalle de postulación"
        acciones={
          <Link href="/postulaciones" className={clasesBoton("secundarioSobreColor")}>
            Volver a postulaciones
          </Link>
        }
      >
        <Aviso tono="peligro">{resPostulacion.mensaje}</Aviso>
      </FranjaEstado>
    );
  }

  const postulacion = resPostulacion.datos;
  const nombrePrograma =
    resProgramas.ok
      ? resProgramas.datos.find((p) => p.id === postulacion.programaId)?.nombre ?? "Programa de beca"
      : "Programa de beca";
  const nombreUniversidad =
    resUniversidades.ok
      ? resUniversidades.datos.find((u) => u.id === postulacion.copiaPerfil.universidadId)?.nombre ??
        "Universidad aliada"
      : "Universidad aliada";

  return (
    <DetallePostulacion
      usuario={usuario}
      periodoActual={periodoActual}
      postulacionInicial={postulacion}
      documentosIniciales={resDocumentos.ok ? resDocumentos.datos : null}
      nombrePrograma={nombrePrograma}
      nombreUniversidad={nombreUniversidad}
      esCoordinador={esCoordinador}
      esPostulante={esPostulante}
    />
  );
}
