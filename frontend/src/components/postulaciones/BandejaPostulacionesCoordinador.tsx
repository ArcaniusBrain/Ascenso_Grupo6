"use client";

import { useMemo, useState } from "react";
import Link from "next/link";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { ListaRetirosCiclo } from "@/components/postulaciones/ListaRetirosCiclo";
import { Aviso } from "@/components/ui/Aviso";
import { clasesBoton } from "@/components/ui/Boton";
import { CampoSelect, type OpcionSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { ProgramaResumenDto, UniversidadResumenDto } from "@/lib/contratos/s2";
import {
  listarPostulacionesBff,
  listarRetirosCicloBff,
  type CicloPostulacionDto,
  type EstadoPostulacion,
  type ListaRetirosCicloDto,
  type PostulacionDto,
} from "@/lib/contratos/s3";
import {
  estadoPostulacionVisual,
  etiquetaCondicionMatricula,
  formatearMarcaTiempoUtc4,
  identificadorCortoPostulante,
  MENSAJE_SIN_CICLOS_COORDINADOR,
  MENSAJE_SIN_POSTULACIONES_COORDINADOR,
} from "@/lib/postulaciones/presentacion";

const OPCIONES_ESTADO: OpcionSelect[] = [
  { valor: "Recibida", etiqueta: "Recibida" },
  { valor: "EnVerificacion", etiqueta: "En verificación" },
  { valor: "NoElegible", etiqueta: "No elegible" },
  { valor: "EnEvaluacion", etiqueta: "En evaluación" },
  { valor: "Otorgada", etiqueta: "Otorgada" },
  { valor: "Rechazada", etiqueta: "Rechazada" },
  { valor: "Retirada", etiqueta: "Retirada" },
];

export function BandejaPostulacionesCoordinador({
  usuario,
  periodoActual,
  ciclos,
  cicloInicialId,
  postulacionesIniciales,
  retirosIniciales,
  programas,
  universidades,
  errorInicial,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  ciclos: CicloPostulacionDto[];
  cicloInicialId: string | null;
  postulacionesIniciales: PostulacionDto[];
  retirosIniciales: ListaRetirosCicloDto | null;
  programas: ProgramaResumenDto[];
  universidades: UniversidadResumenDto[];
  errorInicial: string | null;
}) {
  const [cicloSeleccionadoId, setCicloSeleccionadoId] = useState<string>(cicloInicialId ?? "");
  const [estadoFiltro, setEstadoFiltro] = useState<string>("");
  const [postulaciones, setPostulaciones] = useState<PostulacionDto[]>(postulacionesIniciales);
  const [retiros, setRetiros] = useState<ListaRetirosCicloDto | null>(retirosIniciales);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(errorInicial);

  const nombresPrograma = useMemo(
    () => new Map(programas.map((p) => [p.id, p.nombre])),
    [programas]
  );
  const nombresUniversidad = useMemo(
    () => new Map(universidades.map((u) => [u.id, u.nombre])),
    [universidades]
  );

  const opcionesCiclo: OpcionSelect[] = ciclos.map((c) => ({
    valor: c.id,
    etiqueta: `${nombresPrograma.get(c.programaId) ?? "Programa"} · ${c.codigoPeriodo}`,
  }));

  const postulacionesFiltradas = useMemo(() => {
    if (!estadoFiltro) {
      return postulaciones;
    }
    return postulaciones.filter((p) => p.estado === (estadoFiltro as EstadoPostulacion));
  }, [postulaciones, estadoFiltro]);

  async function manejarCambioCiclo(nuevoCicloId: string) {
    setCicloSeleccionadoId(nuevoCicloId);
    if (!nuevoCicloId) {
      setPostulaciones([]);
      setRetiros(null);
      return;
    }

    setCargando(true);
    setError(null);
    try {
      const [resPostulaciones, resRetiros] = await Promise.all([
        listarPostulacionesBff(nuevoCicloId),
        listarRetirosCicloBff(nuevoCicloId),
      ]);
      setPostulaciones(resPostulaciones);
      setRetiros(resRetiros);
    } catch (err) {
      setError(
        err instanceof ErrorApiAscenso
          ? err.message
          : "No se pudo consultar las postulaciones del ciclo seleccionado."
      );
    } finally {
      setCargando(false);
    }
  }

  const columnas: ColumnaTabla<PostulacionDto>[] = [
    {
      id: "postulante",
      encabezado: "Postulante y perfil",
      principal: true,
      celda: (p) => (
        <div className="flex flex-col gap-0.5">
          <span>{identificadorCortoPostulante(p.postulanteId)}</span>
          <span className="text-pequeno font-normal text-[var(--color-text-muted)]">
            {p.copiaPerfil.carrera} · {nombresUniversidad.get(p.copiaPerfil.universidadId) ?? "Universidad aliada"} ·{" "}
            {etiquetaCondicionMatricula(p.copiaPerfil.condicion)} ({p.copiaPerfil.periodoActual})
          </span>
        </div>
      ),
    },
    {
      id: "programa",
      encabezado: "Programa",
      anchoRem: 13,
      celda: (p) => nombresPrograma.get(p.programaId) ?? "Programa asignado",
    },
    {
      id: "fecha",
      encabezado: "Recibida (UTC-4)",
      anchoRem: 12.5,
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
      periodoActual={periodoActual}
      titulo="Postulaciones"
      subtitulo="Revisa documentos, verifica elegibilidad, resuelve casos límite y consulta retiros de tus programas."
      acciones={
        <Link href="/convocatorias" className={clasesBoton("secundarioSobreColor")}>
          Gestionar convocatorias
        </Link>
      }
    >
      <div className="flex flex-col gap-10">
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}

        {ciclos.length === 0 ? (
          <SeccionPanel titulo="Bandeja de postulaciones">
            <div className="flex flex-col items-start gap-4 py-6">
              <Aviso tono="info">{MENSAJE_SIN_CICLOS_COORDINADOR}</Aviso>
              <Link href="/convocatorias" className={clasesBoton("primario")}>
                Crear ciclo en Convocatorias
              </Link>
            </div>
          </SeccionPanel>
        ) : (
          <>
            <SeccionPanel
              titulo="Bandeja de postulaciones"
              accion={
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                  <div className="w-full sm:w-[16rem]">
                    <CampoSelect
                      etiqueta="Ciclo"
                      opciones={opcionesCiclo}
                      value={cicloSeleccionadoId}
                      onChange={(e) => void manejarCambioCiclo(e.target.value)}
                      disabled={cargando}
                    />
                  </div>
                  <div className="w-full sm:w-[12rem]">
                    <CampoSelect
                      etiqueta="Estado"
                      placeholder="Todos los estados"
                      opciones={OPCIONES_ESTADO}
                      value={estadoFiltro}
                      onChange={(e) => setEstadoFiltro(e.target.value)}
                      disabled={cargando}
                    />
                  </div>
                </div>
              }
            >
              {cargando ? (
                <p className="py-6 text-cuerpo text-[var(--color-text-secondary)]">
                  Cargando postulaciones del ciclo...
                </p>
              ) : (
                <TablaResponsive
                  titulo="Bandeja de postulaciones"
                  columnas={columnas}
                  filas={postulacionesFiltradas}
                  claveFila={(p) => p.id}
                  vacio={MENSAJE_SIN_POSTULACIONES_COORDINADOR}
                  anchoAccionesRem={9}
                  acciones={(p) => (
                    <Link
                      href={`/postulaciones/${encodeURIComponent(p.id)}`}
                      className={clasesBoton("terciario")}
                    >
                      Revisar
                    </Link>
                  )}
                />
              )}
            </SeccionPanel>

            <SeccionPanel titulo="Retiros del ciclo">
              <ListaRetirosCiclo
                retiros={retiros?.retiros ?? []}
                mensajeVacio={retiros?.mensaje ?? null}
              />
            </SeccionPanel>
          </>
        )}
      </div>
    </FranjaEstado>
  );
}
