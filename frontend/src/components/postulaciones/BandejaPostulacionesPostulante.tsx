import Link from "next/link";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { clasesBoton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { PerfilPostulanteDto, PostulacionDto } from "@/lib/contratos/s3";
import {
  esPerfilCompletandoRegistro,
  estadoPostulacionVisual,
  formatearMarcaTiempoUtc4,
  MENSAJE_COMPLETANDO_REGISTRO,
  MENSAJE_SIN_POSTULACIONES_POSTULANTE,
} from "@/lib/postulaciones/presentacion";

export function BandejaPostulacionesPostulante({
  usuario,
  postulaciones,
  perfil,
  programas,
  errorInicial,
}: {
  usuario: UsuarioSesionPublico;
  postulaciones: PostulacionDto[];
  perfil: PerfilPostulanteDto | null;
  programas: ProgramaResumenDto[];
  errorInicial: string | null;
}) {
  const nombresPrograma = new Map(programas.map((p) => [p.id, p.nombre]));
  const completandoRegistro = esPerfilCompletandoRegistro(perfil);

  const columnas: ColumnaTabla<PostulacionDto>[] = [
    {
      id: "programa",
      encabezado: "Programa y periodo",
      principal: true,
      celda: (p) => (
        <div className="flex flex-col gap-0.5">
          <span>{nombresPrograma.get(p.programaId) ?? "Programa de beca"}</span>
          <span className="text-pequeno font-normal text-[var(--color-text-muted)]">
            Periodo {p.codigoPeriodo} · {p.copiaPerfil.carrera}
          </span>
        </div>
      ),
    },
    {
      id: "fecha",
      encabezado: "Enviada (UTC-4)",
      anchoRem: 13,
      celda: (p) => formatearMarcaTiempoUtc4(p.fechaPostulacionUtc),
    },
    {
      id: "estado",
      encabezado: "Estado",
      anchoRem: 9.5,
      celda: (p) => {
        const visual = estadoPostulacionVisual(p.estado);
        return <Estado texto={visual.texto} tono={visual.tono} />;
      },
    },
  ];

  return (
    <FranjaEstado
      tono="inicio"
      usuario={usuario}
      titulo="Mis postulaciones"
      subtitulo="Gestiona tu perfil, carga documentos de soporte y sigue el estado de cada postulación."
      acciones={
        <>
          <Link href="/postulaciones/perfil" className={clasesBoton("secundarioSobreColor")}>
            Mi perfil
          </Link>
          <Link href="/convocatorias" className={clasesBoton("primarioSobreColor")}>
            Ver convocatorias
          </Link>
        </>
      }
    >
      <div className="flex flex-col gap-8">
        {errorInicial ? <Aviso tono="alerta">{errorInicial}</Aviso> : null}

        {completandoRegistro ? (
          <Aviso tono="info" titulo="Perfil en preparación">
            {MENSAJE_COMPLETANDO_REGISTRO}
          </Aviso>
        ) : perfil && !perfil.seccionesCompletas ? (
          <Aviso tono="alerta" titulo="Perfil incompleto">
            <span>
              Completa tus datos antes de postular ({perfil.camposFaltantes.join(", ")}).{" "}
              <Link href="/postulaciones/perfil" className="font-semibold underline">
                Ir a mi perfil
              </Link>
            </span>
          </Aviso>
        ) : null}

        <SeccionPanel titulo="Historial de postulaciones">
          <TablaResponsive
            titulo="Mis postulaciones"
            columnas={columnas}
            filas={postulaciones}
            claveFila={(p) => p.id}
            vacio={MENSAJE_SIN_POSTULACIONES_POSTULANTE}
            anchoAccionesRem={9}
            acciones={(p) => (
              <Link
                href={`/postulaciones/${encodeURIComponent(p.id)}`}
                className={clasesBoton("terciario")}
              >
                Ver detalle
              </Link>
            )}
          />
        </SeccionPanel>
      </div>
    </FranjaEstado>
  );
}
