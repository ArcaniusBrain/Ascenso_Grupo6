"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { ErrorApiAscenso, llamarApiBff } from "@/lib/bff/client";
import type { Caso } from "@/lib/evaluaciones";
import { Puntuaciones } from "./Puntuaciones";
import { Seleccion } from "./Seleccion";

const raiz = "/api/v1/evaluaciones";

const CLASE_INPUT =
  "ascenso-focus h-11 rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] px-3.5 text-cuerpo text-[var(--color-text-primary)] transition-colors focus:border-2 focus:border-[var(--color-border-brand)]";

function Asignacion({
  caso,
  guardar,
}: {
  caso: Caso;
  guardar: (ids: string[], excepcion: boolean) => void;
}) {
  const [ids, setIds] = useState(caso.evaluadores.filter((e) => e.vigente).map((e) => e.usuarioId));
  const [excepcion, setExcepcion] = useState(caso.excepcion);

  if (!caso.evaluadores.length) {
    return (
      <p className="text-cuerpo text-[var(--color-text-secondary)]">
        Este programa aún no tiene comité evaluador.
      </p>
    );
  }

  const nombre = (id?: string) => caso.evaluadores.find((e) => e.usuarioId === id)?.nombre;

  return (
    <div className="grid gap-3 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-subtle)] p-4">
      {caso.aviso ? <Aviso tono="alerta">{caso.aviso}</Aviso> : null}

      {caso.historial
        .filter((a) => a.reemplazaId)
        .map((a) => (
          <p key={a.id} className="text-pequeno text-[var(--color-text-secondary)]">
            {nombre(a.usuarioId)} reemplazó a{" "}
            {nombre(caso.historial.find((b) => b.id === a.reemplazaId)?.usuarioId)}.
          </p>
        ))}

      <div className="grid gap-2">
        {caso.evaluadores.map((e) => (
          <label
            key={e.usuarioId}
            className="flex items-center gap-3 text-cuerpo text-[var(--color-text-primary)]"
          >
            <input
              type="checkbox"
              className="size-4 accent-[var(--color-bg-brand-strong)]"
              disabled={e.conflicto || e.vigente}
              checked={ids.includes(e.usuarioId)}
              onChange={(ev) => {
                setIds(
                  ev.target.checked ? [...ids, e.usuarioId] : ids.filter((id) => id !== e.usuarioId)
                );
                setExcepcion(false);
              }}
            />
            <span>
              {e.nombre}
              {e.conflicto ? " · Conflicto declarado" : e.vigente ? " · Asignación vigente" : ""}
            </span>
          </label>
        ))}
      </div>

      {ids.length === 1 ? (
        <label className="flex items-center gap-3 text-pequeno font-medium text-[var(--color-text-secondary)]">
          <input
            type="checkbox"
            className="size-4 accent-[var(--color-bg-brand-strong)]"
            checked={excepcion}
            disabled={caso.excepcion}
            onChange={(e) => setExcepcion(e.target.checked)}
          />
          <span>Autorizo la excepción de un solo evaluador bajo mi responsabilidad</span>
        </label>
      ) : null}

      <div>
        <Boton disabled={ids.length === 0} onClick={() => guardar(ids, excepcion)}>
          Confirmar asignación
        </Boton>
      </div>
    </div>
  );
}

export function BandejaEvaluacion({
  coordinador,
  inicial,
  nombresProgramas = {},
}: {
  coordinador: boolean;
  inicial: Caso[] | null;
  nombresProgramas?: Record<string, string>;
}) {
  const [casos, setCasos] = useState(inicial);
  const [ciclo, setCiclo] = useState("");
  const [confirmar, setConfirmar] = useState("");
  const [mensaje, setMensaje] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const [referencia, setReferencia] = useState("");

  const visibles = (casos ?? []).filter((c) => !ciclo || c.cicloId === ciclo);

  async function ejecutar(operacion?: () => Promise<unknown>, exito = "") {
    setOcupado(true);
    setMensaje("");
    try {
      if (operacion) await operacion();
      setConfirmar("");
      setReferencia("");
      setCasos(null);
      setCasos(await llamarApiBff<Caso[]>(raiz + "/casos", { cache: "no-store" }));
      setMensaje(exito);
    } catch (error) {
      if (error instanceof ErrorApiAscenso && [401, 403, 409].includes(error.status)) setCasos(null);
      setMensaje(error instanceof Error ? error.message : "Error al consultar las asignaciones.");
    } finally {
      setOcupado(false);
    }
  }

  function declarar(id: string) {
    return ejecutar(
      () => llamarApiBff(raiz + "/postulaciones/" + id + "/conflicto", { method: "POST" }),
      "Conflicto registrado. La restricción también se aplica a futuras postulaciones de esta persona."
    );
  }

  function accionConflicto(id: string) {
    return confirmar === id ? (
      <div
        role="alert"
        className="grid gap-3 rounded-[var(--radius-md)] bg-[var(--color-bg-danger-soft)] p-4 text-cuerpo text-[var(--color-text-primary)]"
      >
        <p className="font-medium">
          La declaración es permanente y se aplica a todas las postulaciones de esta persona. ¿Deseas
          confirmarla?
        </p>
        <div className="flex flex-wrap gap-3">
          <Boton variante="peligro" onClick={() => declarar(id)}>
            Confirmar conflicto
          </Boton>
          <Boton variante="secundario" onClick={() => setConfirmar("")}>
            Cancelar
          </Boton>
        </div>
      </div>
    ) : (
      <Boton variante="secundario" onClick={() => setConfirmar(id)}>
        Declarar conflicto de interés
      </Boton>
    );
  }

  return (
    <SeccionPanel
      titulo={coordinador ? "Asignación de evaluadores" : "Expedientes asignados"}
      accion={
        <Boton variante="secundario" cargando={ocupado} onClick={() => ejecutar()}>
          Actualizar
        </Boton>
      }
    >
      <fieldset disabled={ocupado} className="mt-5 grid min-w-0 gap-6">
        {mensaje ? <Aviso tono="info">{mensaje}</Aviso> : null}

        {!casos && !ocupado ? (
          <p className="py-6 text-cuerpo text-[var(--color-text-secondary)]">
            Actualiza la bandeja para consultar los casos vigentes.
          </p>
        ) : null}

        {casos ? (
          <>
            <div className="flex flex-wrap items-end gap-4">
              <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
                <span>Filtrar por ciclo</span>
                <select
                  value={ciclo}
                  onChange={(e) => {
                    setCiclo(e.target.value);
                    setConfirmar("");
                  }}
                  className={CLASE_INPUT}
                >
                  <option value="">Todos los ciclos</option>
                  {Array.from(new Map(casos.map((c) => [c.cicloId, c.periodo]))).map(([id, periodo]) => (
                    <option key={id} value={id}>
                      {periodo} · {id.slice(0, 8)}
                    </option>
                  ))}
                </select>
              </label>
            </div>

            <details className="rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-subtle)] p-4">
              <summary className="cursor-pointer font-display text-cuerpo font-semibold text-[var(--color-text-primary)]">
                Selección por ciclo para coordinación o jefatura
              </summary>
              <div className="mt-4 grid gap-4">
                <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
                  <span>Identificador del ciclo</span>
                  <input
                    className={`${CLASE_INPUT} w-full`}
                    value={ciclo}
                    onChange={(e) => setCiclo(e.target.value.trim())}
                    placeholder="Selecciona el ciclo arriba o indica su UUID"
                  />
                </label>
                {/^[a-f0-9-]{36}$/i.test(ciclo) ? (
                  <Seleccion key={ciclo} ciclo={ciclo} coordinador={coordinador} />
                ) : null}
              </div>
            </details>

            {!visibles.some((c) => c.enEvaluacion) ? (
              <p className="py-6 text-cuerpo text-[var(--color-text-secondary)]">
                {coordinador
                  ? "No hay postulaciones en evaluación para asignar."
                  : "No tienes postulaciones asignadas."}
              </p>
            ) : null}

            <div className="grid gap-4">
              {visibles.map((c) => {
                const nombreProg = nombresProgramas[c.programaId];
                return (
                  <article
                    key={c.postulacionId + c.version}
                    className="grid gap-4 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-5"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-3">
                      <div className="flex flex-wrap items-center gap-3">
                        <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
                          {c.carrera} · {c.periodo}
                        </h3>
                        {nombreProg ? <Estado texto={nombreProg} tono="info" /> : null}
                        {!c.enEvaluacion ? (
                          <Estado texto="No elegible · Solo declaración de conflicto" tono="alerta" />
                        ) : null}
                      </div>
                    </div>

                    <p className="break-all text-pequeno text-[var(--color-text-secondary)]">
                      Postulante {c.postulanteId} · Postulación {c.postulacionId}
                    </p>

                    {c.conflictoPropio ? (
                      <Aviso tono="alerta">
                        Conflicto declarado. No puedes decidir sobre esta postulación.
                      </Aviso>
                    ) : (
                      <>
                        <div>{accionConflicto(c.postulacionId)}</div>
                        {!coordinador && c.enEvaluacion ? <Puntuaciones id={c.postulacionId} /> : null}
                        {coordinador && c.enEvaluacion ? (
                          <Asignacion
                            caso={c}
                            guardar={(evaluadores, autorizarExcepcion) =>
                              ejecutar(
                                () =>
                                  llamarApiBff(
                                    raiz + "/programas/" + c.programaId + "/asignaciones/" + c.postulacionId,
                                    {
                                      method: "PUT",
                                      body: { evaluadores, autorizarExcepcion, version: c.version },
                                    }
                                  ),
                                "Asignación guardada."
                              )
                            }
                          />
                        ) : null}
                      </>
                    )}
                  </article>
                );
              })}
            </div>

            <details className="rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-subtle)] p-4">
              <summary className="cursor-pointer font-display text-cuerpo font-semibold text-[var(--color-text-primary)]">
                Declarar conflicto antes de una asignación
              </summary>
              <div className="mt-4 grid gap-3">
                <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
                  <span>Identificador de la postulación</span>
                  <input
                    className={CLASE_INPUT}
                    value={referencia}
                    onChange={(e) => {
                      setReferencia(e.target.value.trim());
                      setConfirmar("");
                    }}
                    placeholder="00000000-0000-0000-0000-000000000000"
                  />
                </label>
                {/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(referencia)
                  ? accionConflicto(referencia)
                  : null}
              </div>
            </details>
          </>
        ) : null}
      </fieldset>
    </SeccionPanel>
  );
}
