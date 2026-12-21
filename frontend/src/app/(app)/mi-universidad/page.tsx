import type { Metadata } from "next";
import type { ReactNode } from "react";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { BecariosUniversidadVista } from "@/components/reportes-academicos/BecariosUniversidadVista";
import { Aviso } from "@/components/ui/Aviso";
import { AvisoFranja } from "@/components/ui/AvisoFranja";
import type { AlertaMatriculaNoReconocidaDto } from "@/lib/contratos/s5-reportes-academicos";
import { AVISO_NOMBRES_FALTANTES, faltanNombres, filasBecarios } from "@/lib/reportes-academicos/presentacion";
import { reaccionarAError } from "@/lib/reportes-academicos/respuestas";
import { cargarContextoUniversidad } from "@/lib/reportes-academicos/servidor";

export const metadata: Metadata = { title: "Mi universidad" };

/**
 * Becarios de la universidad del enlace (RF-24 · HU-24.2, HU-24.3; design D5). S5 solo devuelve los de su universidad;
 * un enlace sin universidad, u otro rol, recibe el 403 de S5 tal cual y sin datos.
 */
export default async function MiUniversidadPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);

  const [listaPeriodos, contexto, alertas] = await Promise.all([
    cargarListaPeriodosServidor(),
    cargarContextoUniversidad(usuario.universidadId),
    obtenerDelServicio<AlertaMatriculaNoReconocidaDto[]>(
      "/api/v1/seguimiento/alertas-matricula-no-reconocida",
      "No se pudieron consultar las alertas de matrícula."
    ),
  ]);
  const { becarios, programas, nombreUniversidad } = contexto;

  const titulo = nombreUniversidad ? `Becarios de ${nombreUniversidad}` : "Becarios de tu universidad";
  // Figma 23: las alertas de matrícula no reconocida van a todo el ancho bajo la franja, un mensaje de S5 por línea.
  const mensajesMatricula = alertas.ok ? alertas.datos.map((a) => a.mensaje) : [];
  const aviso =
    mensajesMatricula.length > 0 ? (
      <AvisoFranja
        tono="alerta"
        texto={mensajesMatricula.map((m, i) => (
          <span key={`${i}-${m}`} className="block">
            {m}
          </span>
        ))}
      />
    ) : undefined;

  const franja = (contenido: ReactNode, conAviso = false) => (
    <FranjaEstado
      tono="proceso"
      aviso={conAviso ? aviso : undefined}
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo={titulo}
      subtitulo="Registra sus reportes académicos y asigna el código de estudiante con el que tu universidad los envía."
    >
      {contenido}
    </FranjaEstado>
  );

  if (!becarios.ok) {
    const reaccion = reaccionarAError(becarios);
    if (reaccion.tipo === "iniciarSesion") {
      redirect("/login");
    }
    return franja(<Aviso tono="peligro">{reaccion.mensaje}</Aviso>);
  }

  return franja(
    <BecariosUniversidadVista
      filas={filasBecarios(becarios.datos, programas)}
      avisoNombres={faltanNombres(becarios.datos) ? AVISO_NOMBRES_FALTANTES : null}
    />,
    true
  );
}
