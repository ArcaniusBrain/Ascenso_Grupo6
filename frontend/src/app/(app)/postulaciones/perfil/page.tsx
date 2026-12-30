import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { FormularioMiPerfil } from "@/components/postulaciones/FormularioMiPerfil";
import { Aviso } from "@/components/ui/Aviso";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { UniversidadResumenDto } from "@/lib/contratos/s2";
import type { PerfilPostulanteDto } from "@/lib/contratos/s3";

export const dynamic = "force-dynamic";
export const metadata: Metadata = { title: "Mi perfil de postulante" };

export default async function MiPerfilPostulantePage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const roles = usuario.roles.map((r) => r.toUpperCase());

  if (!roles.includes("POSTULANTE")) {
    return (
      <FranjaEstado usuario={usuario} titulo="Mi perfil de postulante">
        <Aviso tono="peligro">Esta vista está disponible únicamente para personas postulantes.</Aviso>
      </FranjaEstado>
    );
  }

  const [resPerfil, resUniversidades] = await Promise.all([
    obtenerDelServicio<PerfilPostulanteDto>(
      "/api/v1/postulantes/mi-perfil",
      "No se pudo consultar tu perfil."
    ),
    obtenerDelServicio<UniversidadResumenDto[]>(
      "/api/v1/universidades",
      "No se pudo consultar las universidades aliadas."
    ),
  ]);

  return (
    <FormularioMiPerfil
      usuario={usuario}
      perfilInicial={resPerfil.ok ? resPerfil.datos : null}
      universidades={resUniversidades.ok ? resUniversidades.datos : []}
      errorInicial={resPerfil.ok ? null : resPerfil.mensaje}
    />
  );
}
