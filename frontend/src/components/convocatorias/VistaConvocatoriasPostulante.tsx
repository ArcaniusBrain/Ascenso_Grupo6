"use client";

import { useMemo, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton, clasesBoton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import {
  crearPostulacionBff,
  type CicloPostulacionDto,
  type PerfilPostulanteDto,
  type VentanaCicloDto,
} from "@/lib/contratos/s3";
import { formatearFechaCorta } from "@/lib/formato";
import {
  esPerfilCompletandoRegistro,
  formatearVentanaUtc4,
  MENSAJE_COMPLETANDO_REGISTRO,
  MENSAJE_SIN_CONVOCATORIAS,
  puedePostularEnVentana,
  resumirCriterio,
} from "@/lib/postulaciones/presentacion";

export function VistaConvocatoriasPostulante({
  usuario,
  periodoActual,
  ciclos,
  mensajeLista,
  ventanasPorCiclo,
  programas,
  perfil,
  errorInicial,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  ciclos: CicloPostulacionDto[];
  mensajeLista: string | null;
  ventanasPorCiclo: Record<string, VentanaCicloDto | null>;
  programas: ProgramaResumenDto[];
  perfil: PerfilPostulanteDto | null;
  errorInicial: string | null;
}) {
  const router = useRouter();
  const [enviandoCicloId, setEnviandoCicloId] = useState<string | null>(null);
  const [errorPostulacion, setErrorPostulacion] = useState<string | null>(null);

  const nombresPrograma = useMemo(
    () => new Map(programas.map((p) => [p.id, p.nombre])),
    [programas]
  );

  const perfilPendienteRegistro = esPerfilCompletandoRegistro(perfil);
  const perfilIncompleto = Boolean(perfil && !perfilPendienteRegistro && !perfil.seccionesCompletas);

  async function manejarPostular(cicloId: string) {
    setEnviandoCicloId(cicloId);
    setErrorPostulacion(null);
    try {
      const creada = await crearPostulacionBff({ cicloId });
      router.push(`/postulaciones/${encodeURIComponent(creada.id)}`);
    } catch (err) {
      setErrorPostulacion(
        err instanceof ErrorApiAscenso ? err.message : "No se pudo registrar tu postulación."
      );
    } finally {
      setEnviandoCicloId(null);
    }
  }

  return (
    <FranjaEstado
      tono="inicio"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Convocatorias"
      subtitulo="Consulta las convocatorias abiertas y postula dentro de su ventana en hora UTC-4."
      acciones={
        <Link href="/postulaciones/perfil" className={clasesBoton("secundarioSobreColor")}>
          Mi perfil
        </Link>
      }
    >
      <div className="flex flex-col gap-6">
        {errorInicial ? <Aviso tono="alerta">{errorInicial}</Aviso> : null}
        {errorPostulacion ? (
          <Aviso tono="peligro" titulo="No se pudo completar la postulación">
            {errorPostulacion}
          </Aviso>
        ) : null}

        {perfilPendienteRegistro ? (
          <Aviso tono="info" titulo="Perfil en preparación">
            {MENSAJE_COMPLETANDO_REGISTRO}
          </Aviso>
        ) : perfilIncompleto ? (
          <Aviso tono="alerta" titulo="Completa tu perfil antes de postular">
            <span>
              Te faltan datos obligatorios en tu perfil ({perfil?.camposFaltantes.join(", ")}).{" "}
              <Link href="/postulaciones/perfil" className="font-semibold underline">
                Completar mi perfil
              </Link>
            </span>
          </Aviso>
        ) : null}

        <SeccionPanel titulo="Convocatorias publicadas">
          {ciclos.length === 0 ? (
            <p className="py-6 text-cuerpo text-[var(--color-text-secondary)]">
              {mensajeLista ?? MENSAJE_SIN_CONVOCATORIAS}
            </p>
          ) : (
            <div className="grid grid-cols-1 gap-6 pt-4 lg:grid-cols-2">
              {ciclos.map((ciclo) => {
                const ventana = ventanasPorCiclo[ciclo.id] ?? null;
                const admite = ventana ? puedePostularEnVentana(ventana) : true;
                const nombrePrograma = nombresPrograma.get(ciclo.programaId) ?? "Programa de beca";

                return (
                  <article
                    key={ciclo.id}
                    className="flex flex-col justify-between gap-4 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-5"
                  >
                    <div className="flex flex-col gap-3">
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <div className="min-w-0">
                          <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
                            {nombrePrograma}
                          </h3>
                          <p className="text-pequeno text-[var(--color-text-muted)]">
                            Periodo {ciclo.codigoPeriodo}
                          </p>
                        </div>
                        <Estado
                          texto={admite ? "Ventana abierta" : "Ventana cerrada"}
                          tono={admite ? "exito" : "alerta"}
                        />
                      </div>

                      <FilaDato
                        etiqueta="Ventana (UTC-4)"
                        valor={formatearVentanaUtc4(ciclo.fechaApertura, ciclo.fechaCierre)}
                        conBorde
                        compacta
                      />
                      <FilaDato
                        etiqueta="Cupo de becarios nuevos"
                        valor={ciclo.cupoNuevos}
                        conBorde
                        compacta
                      />
                      {ventana?.inicioInscripcionesUniversidad ? (
                        <FilaDato
                          etiqueta="Inicio inscripciones tu universidad"
                          valor={formatearFechaCorta(ventana.inicioInscripcionesUniversidad)}
                          conBorde
                          compacta
                        />
                      ) : null}

                      {ventana && !ventana.admitePostulaciones && ventana.mensaje ? (
                        <Aviso tono="alerta">{ventana.mensaje}</Aviso>
                      ) : null}

                      {ciclo.criterios.length > 0 ? (
                        <div className="flex flex-col gap-1 pt-1">
                          <p className="text-etiqueta font-medium text-[var(--color-text-secondary)]">
                            Criterios adicionales
                          </p>
                          <ul className="list-disc pl-5 text-pequeno text-[var(--color-text-secondary)]">
                            {ciclo.criterios.map((cr, idx) => (
                              <li key={`${ciclo.id}-cr-${idx}`}>{resumirCriterio(cr)}</li>
                            ))}
                          </ul>
                        </div>
                      ) : null}

                      {ciclo.documentos.length > 0 ? (
                        <div className="flex flex-col gap-1 pt-1">
                          <p className="text-etiqueta font-medium text-[var(--color-text-secondary)]">
                            Documentos requeridos
                          </p>
                          <ul className="list-disc pl-5 text-pequeno text-[var(--color-text-secondary)]">
                            {ciclo.documentos.map((doc, idx) => (
                              <li key={`${ciclo.id}-doc-${idx}`}>
                                {doc.nombre} ({doc.obligatorio ? "Obligatorio" : "Opcional"})
                              </li>
                            ))}
                          </ul>
                        </div>
                      ) : null}
                    </div>

                    <div className="flex flex-wrap justify-end gap-3 border-t border-[var(--color-border-default)] pt-4">
                      <Boton
                        variante="primario"
                        disabled={!admite || perfilPendienteRegistro || enviandoCicloId !== null}
                        cargando={enviandoCicloId === ciclo.id}
                        onClick={() => void manejarPostular(ciclo.id)}
                      >
                        Postular
                      </Boton>
                    </div>
                  </article>
                );
              })}
            </div>
          )}
        </SeccionPanel>
      </div>
    </FranjaEstado>
  );
}
