"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";

type Criterio = { id: string; nombre: string; minimo: number; maximo: number; peso: number };
type Rubrica = { id: string; version: number; criterios: Criterio[] };
type Nota = { criterioId: string; puntos: number; comentario: string | null };
type Registro = { version: number; enviadaUtc: string | null; puntuaciones: Nota[]; observaciones: string | null };
type Ficha = {
  rubrica: Rubrica;
  cierreRevision: string;
  cerrado: boolean;
  propia: Registro | null;
  ajenas: { puntuaciones: Pick<Nota, "criterioId" | "puntos">[] }[];
};
type Periodo = {
  cicloId: string;
  programaId: string;
  periodo: string;
  version: number;
  fechaCierre: string;
  cierreRevision: string | null;
  rubrica: Rubrica | null;
};

const CLASE_CONTROL =
  "ascenso-focus h-11 rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] px-3.5 text-cuerpo text-[var(--color-text-primary)] transition-colors focus:border-2 focus:border-[var(--color-border-brand)] disabled:cursor-not-allowed disabled:bg-[var(--color-bg-muted)]";

const CLASE_TEXTAREA =
  "ascenso-focus min-h-[5.5rem] w-full rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] px-3.5 py-2.5 text-cuerpo text-[var(--color-text-primary)] transition-colors focus:border-2 focus:border-[var(--color-border-brand)] disabled:cursor-not-allowed disabled:bg-[var(--color-bg-muted)]";

export function PeriodosEvaluacion({
  inicial,
  nombresProgramas = {},
}: {
  inicial: Periodo[] | null;
  nombresProgramas?: Record<string, string>;
}) {
  const [lista, actualizar] = useState(inicial);
  const [estado, informar] = useState("");
  const [esError, setEsError] = useState(false);
  const [ocupado, esperar] = useState(false);

  async function abrir(c: Periodo, fecha: string) {
    esperar(true);
    setEsError(false);
    try {
      const abierto = await llamarApiBff<Periodo>("/api/v1/ciclos/" + c.cicloId + "/abrir-evaluacion", {
        method: "POST",
        body: { version: c.version, cierreRevision: fecha + "T23:59:59-04:00" },
      });
      actualizar(lista?.map((x) => (x.cicloId === c.cicloId ? abierto : x)) ?? []);
      informar("Periodo abierto. La rúbrica del ciclo quedó fijada.");
    } catch (e) {
      setEsError(true);
      informar((e as Error).message);
    } finally {
      esperar(false);
    }
  }

  return (
    <SeccionPanel titulo="Convocatorias y ventanas de revisión">
      {estado ? (
        <div className="pt-4">
          <Aviso tono={esError ? "peligro" : "exito"}>{estado}</Aviso>
        </div>
      ) : (
        <p role="status" className="sr-only" />
      )}

      {!lista ? (
        <div className="py-10 text-cuerpo text-[var(--color-text-secondary)]">
          No se pudieron consultar los ciclos.
        </div>
      ) : !lista.length ? (
        <div className="py-10 text-cuerpo text-[var(--color-text-secondary)]">
          No hay ciclos registrados en este momento.
        </div>
      ) : (
        <div className="divide-y divide-[var(--color-border-default)]">
          {lista.map((c) => {
            const nombrePrograma = nombresProgramas[c.programaId] ?? `Programa ${c.programaId}`;
            return (
              <article
                key={c.cicloId}
                className="flex flex-col justify-between gap-5 py-6 lg:flex-row lg:items-center"
              >
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-3">
                    <h3 className="font-display text-h2 font-semibold leading-[1.625rem] text-[var(--color-text-primary)]">
                      {nombrePrograma}
                    </h3>
                    <Estado texto={`Periodo ${c.periodo}`} tono="info" />
                    <Estado
                      texto={c.rubrica ? "Evaluación abierta" : "Pendiente de apertura"}
                      tono={c.rubrica ? "exito" : "alerta"}
                    />
                  </div>
                  <p className="mt-1.5 text-cuerpo leading-[1.375rem] text-[var(--color-text-secondary)]">
                    Cierre de convocatoria: <span className="font-semibold text-[var(--color-text-primary)]">{c.fechaCierre}</span>
                    {c.rubrica ? (
                      <>
                        {" "}
                        · Rúbrica v{c.rubrica.version} fijada · Cierre de revisión:{" "}
                        <span className="font-semibold text-[var(--color-text-primary)]">
                          {c.cierreRevision}
                        </span>{" "}
                        (UTC−4)
                      </>
                    ) : null}
                  </p>
                </div>

                {!c.rubrica ? (
                  <form
                    className="flex flex-wrap items-end gap-3"
                    onSubmit={(e) => {
                      e.preventDefault();
                      const fecha = String(new FormData(e.currentTarget).get("fecha"));
                      if (window.confirm("¿Abrir la evaluación y fijar definitivamente la rúbrica del ciclo?")) {
                        void abrir(c, fecha);
                      }
                    }}
                  >
                    <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
                      <span>Cierre de revisión (UTC−4)</span>
                      <input name="fecha" type="date" required className={CLASE_CONTROL} />
                    </label>
                    <Boton type="submit" disabled={ocupado} cargando={ocupado}>
                      Abrir evaluación
                    </Boton>
                  </form>
                ) : null}
              </article>
            );
          })}
        </div>
      )}
    </SeccionPanel>
  );
}

export function Puntuaciones({ id, inicial = null }: { id: string; inicial?: Ficha | null }) {
  const [ficha, mostrar] = useState(inicial);
  const [estado, informar] = useState("");
  const [ocupado, esperar] = useState(false);
  const ruta = "/api/v1/postulaciones/" + id + "/evaluaciones";

  async function solicitar(body?: unknown) {
    esperar(true);
    informar("");
    try {
      const nueva = await llamarApiBff<Ficha>(ruta, body ? { method: "POST", body } : {});
      mostrar(nueva);
      if (body) informar(nueva.propia?.enviadaUtc ? "Evaluación enviada." : "Borrador guardado.");
    } catch (e) {
      if ([401, 403].includes((e as { status: number }).status)) mostrar(null);
      informar((e as Error).message);
    } finally {
      esperar(false);
    }
  }

  const bloqueado = ocupado || ficha?.cerrado || !!ficha?.propia?.enviadaUtc;

  return (
    <section className="flex flex-col gap-4 pt-2">
      {estado ? (
        <Aviso tono="info">{estado}</Aviso>
      ) : (
        <p role="status" className="sr-only" />
      )}

      {!ficha ? (
        <div>
          <Boton disabled={ocupado} cargando={ocupado} onClick={() => solicitar()}>
            Consultar evaluación
          </Boton>
        </div>
      ) : (
        <form
          className="flex flex-col gap-5 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-subtle)] p-5"
          onSubmit={(e) => {
            e.preventDefault();
            const enviar = (e.nativeEvent as SubmitEvent).submitter?.getAttribute("value") === "enviar";
            const campos = new FormData(e.currentTarget);
            const puntuaciones: Nota[] = [];
            for (const c of ficha.rubrica.criterios) {
              const valor = campos.get(c.id);
              const comentario = String(campos.get("comentario-" + c.id) ?? "");
              if (valor === "" || valor === null) {
                if (enviar || comentario.trim()) return informar("Falta puntuar: " + c.nombre + ".");
              } else {
                puntuaciones.push({ criterioId: c.id, puntos: Number(valor), comentario });
              }
            }
            if (enviar && !window.confirm("¿Enviar tu evaluación definitiva?")) return;
            void solicitar({
              rubricaAplicadaId: ficha.rubrica.id,
              version: ficha.propia?.version ?? 0,
              puntuaciones,
              observaciones: campos.get("observaciones"),
              enviar,
            });
          }}
        >
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--color-border-default)] pb-3">
            <div className="flex flex-wrap items-center gap-3">
              <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
                Rúbrica v{ficha.rubrica.version}
              </h3>
              <Estado
                texto={ficha.propia?.enviadaUtc ? "Enviada" : "Borrador"}
                tono={ficha.propia?.enviadaUtc ? "exito" : "info"}
              />
            </div>
            <p className="text-pequeno text-[var(--color-text-secondary)]">
              {ficha.cerrado ? "Periodo cerrado" : "Cierre de revisión"} · {ficha.cierreRevision} (UTC−4)
            </p>
          </div>

          <fieldset disabled={bloqueado} className="flex flex-col gap-4">
            {ficha.rubrica.criterios.map((c) => {
              const n = ficha.propia?.puntuaciones.find((p) => p.criterioId === c.id);
              return (
                <fieldset
                  key={c.id}
                  className="grid gap-3 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-4"
                >
                  <legend className="px-1 font-display text-cuerpo font-semibold text-[var(--color-text-primary)]">
                    {c.nombre} · {c.peso} %
                  </legend>
                  <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)] sm:max-w-xs">
                    <span>
                      Puntos ({c.minimo} a {c.maximo})
                    </span>
                    <input
                      type="number"
                      step="any"
                      name={c.id}
                      min={c.minimo}
                      max={c.maximo}
                      defaultValue={n?.puntos}
                      className={CLASE_CONTROL}
                    />
                  </label>
                  <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
                    <span>Comentario</span>
                    <textarea
                      name={"comentario-" + c.id}
                      defaultValue={n?.comentario ?? ""}
                      className={CLASE_TEXTAREA}
                    />
                  </label>
                </fieldset>
              );
            })}

            <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
              <span>Observaciones generales</span>
              <textarea
                name="observaciones"
                defaultValue={ficha.propia?.observaciones ?? ""}
                className={CLASE_TEXTAREA}
              />
            </label>

            {!ficha.cerrado && !ficha.propia?.enviadaUtc ? (
              <div className="flex flex-wrap items-center gap-3 pt-1">
                <Boton type="submit" variante="secundario">
                  Guardar borrador
                </Boton>
                <Boton type="submit" value="enviar">
                  Enviar evaluación
                </Boton>
              </div>
            ) : null}
          </fieldset>

          {ficha.cerrado &&
            ficha.ajenas.map((a, i) => (
              <section
                key={i}
                className="rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-4"
              >
                <h4 className="font-display text-cuerpo font-semibold text-[var(--color-text-primary)]">
                  Evaluación {i + 1} del comité
                </h4>
                <div className="mt-2 space-y-1 text-cuerpo text-[var(--color-text-secondary)]">
                  {a.puntuaciones.map((n) => (
                    <p key={n.criterioId}>
                      {ficha.rubrica.criterios.find((c) => c.id === n.criterioId)?.nombre} ·{" "}
                      <span className="font-semibold text-[var(--color-text-primary)]">{n.puntos}</span>
                    </p>
                  ))}
                </div>
              </section>
            ))}
        </form>
      )}
    </section>
  );
}
