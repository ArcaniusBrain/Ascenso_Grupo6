"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { llamarApiBff } from "@/lib/bff/client";

type Fila = {
  id: string;
  puesto: number;
  total: number;
  discrepancia: boolean | null;
  dentro: boolean;
  empate: boolean;
};

export type Vista = {
  ranking: { cupo: number; insuficiente: boolean; filas: Fila[] } | null;
  pendientes: Record<string, string>;
  seleccionados: string[];
  espera: { id: string; puesto: number; vence: string }[];
  revision: string;
  puedeConfirmarEspera: boolean;
};

const CLASE_TEXTAREA =
  "ascenso-focus min-h-[5rem] w-full rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] px-3.5 py-2.5 text-cuerpo text-[var(--color-text-primary)] transition-colors focus:border-2 focus:border-[var(--color-border-brand)]";

export function Seleccion({
  ciclo,
  coordinador,
  inicial,
}: {
  ciclo: string;
  coordinador: boolean;
  inicial?: Vista;
}) {
  const [vista, ver] = useState(inicial);
  const [mensaje, informar] = useState("");
  const [ocupado, esperar] = useState(false);
  const [ids, elegir] = useState<string[]>([]);
  const [motivo, justificar] = useState("");
  const [orden, ordenar] = useState<Fila[]>([]);
  const [operacion, guardar] = useState<string>();
  const raiz = "/api/v1/ciclos/" + ciclo + "/";

  async function solicitar(ruta: string, method = "GET") {
    if (
      method === "POST" &&
      ruta !== "consolidar" &&
      !window.confirm(
        ruta === "seleccion" ? "¿Confirmar la selección definitiva?" : "¿Fijar el orden de espera?"
      )
    ) {
      return;
    }
    esperar(true);
    informar("");
    try {
      const correlationId = operacion ?? crypto.randomUUID();
      guardar(correlationId);
      const body =
        ruta === "seleccion"
          ? { seleccionados: ids, justificacion: motivo, revision: vista?.revision, correlationId }
          : ruta === "lista-espera" && method === "POST"
            ? { revision: vista?.revision, orden: orden.map((f) => f.id) }
            : undefined;
      const datos = await llamarApiBff<Vista>(raiz + ruta, { method, body, cache: "no-store" });
      ver(datos);
      ordenar(
        datos.ranking?.filas.filter(
          (f) => !datos.seleccionados.includes(f.id) && (datos.seleccionados.length > 0 || !f.dentro)
        ) ?? []
      );
      elegir([]);
      guardar(undefined);
      justificar("");
      if (method === "POST") {
        informar(
          ruta === "consolidar"
            ? "Consolidación revisada. Consulta el ranking."
            : ruta === "seleccion"
              ? "Selección registrada."
              : "Lista de espera consultada tras la confirmación."
        );
      }
    } catch (e) {
      informar((e as Error).message);
      if ([401, 403, 409].includes((e as { status: number }).status)) ver(undefined);
    } finally {
      esperar(false);
    }
  }

  return (
    <section className="grid gap-4 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-5">
      <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
        Selección del ciclo
      </h3>
      <div className="flex flex-wrap gap-2">
        {coordinador ? (
          <Boton disabled={ocupado} onClick={() => solicitar("consolidar", "POST")}>
            Consolidar pendientes
          </Boton>
        ) : null}
        <Boton disabled={ocupado} onClick={() => solicitar("ranking")}>
          Consultar ranking
        </Boton>
        <Boton variante="secundario" disabled={ocupado} onClick={() => solicitar("lista-espera")}>
          Consultar espera
        </Boton>
      </div>

      {mensaje ? <Aviso tono="info">{mensaje}</Aviso> : <p role="status" className="sr-only" />}

      {vista ? (
        <>
          {Object.entries(vista.pendientes).map(([id, texto]) => (
            <p key={id} className="text-pequeno text-[var(--color-text-secondary)]">
              {id} · Pendiente de consolidar · {texto}
            </p>
          ))}

          {vista.ranking ? (
            <>
              {vista.ranking.filas.length > 0 ? (
                <p className="text-cuerpo font-semibold text-[var(--color-text-primary)]">
                  Cupo efectivo para esta consulta · {vista.ranking.cupo}
                </p>
              ) : null}
              {vista.ranking.insuficiente ? (
                <Aviso tono="alerta">
                  Presupuesto insuficiente para el cupo: requiere resolución (HU-10.1)
                </Aviso>
              ) : null}
              {!vista.ranking.filas.length ? (
                <p className="text-cuerpo text-[var(--color-text-secondary)]">
                  No hay postulaciones con puntuación consolidada en este ciclo.
                </p>
              ) : null}
              <div className="divide-y divide-[var(--color-border-default)]">
                {vista.ranking.filas.map((f) => (
                  <label
                    className="flex flex-wrap items-center gap-2.5 py-2.5 text-cuerpo text-[var(--color-text-primary)]"
                    key={f.id}
                  >
                    {!vista.seleccionados.length ? (
                      <input
                        type="checkbox"
                        className="size-4 accent-[var(--color-bg-brand-strong)]"
                        disabled={ocupado}
                        checked={ids.includes(f.id)}
                        onChange={(e) =>
                          elegir(e.target.checked ? [...ids, f.id] : ids.filter((x) => x !== f.id))
                        }
                      />
                    ) : null}
                    <span>
                      {f.puesto}. {f.id} · {f.total} puntos ·{" "}
                      {f.empate ? "Empate en el corte" : f.dentro ? "Dentro del cupo" : "Fuera del cupo"}
                    </span>
                    {f.discrepancia === true ? (
                      <strong className="text-pequeno text-[var(--color-text-warning)]">
                        Diferencia grande entre evaluadores: revisar para desempate
                      </strong>
                    ) : null}
                    {f.discrepancia === null ? (
                      <span className="text-pequeno text-[var(--color-text-muted)]">
                        Discrepancia pendiente de criterio
                      </span>
                    ) : null}
                  </label>
                ))}
              </div>
              {!vista.seleccionados.length && vista.ranking.filas.length > 0 ? (
                <div className="grid gap-3 pt-2">
                  <label className="flex flex-col gap-1.5 text-etiqueta font-semibold text-[var(--color-text-primary)]">
                    <span>Justificación de la decisión</span>
                    <textarea
                      className={CLASE_TEXTAREA}
                      value={motivo}
                      onChange={(e) => justificar(e.target.value)}
                    />
                  </label>
                  <div>
                    <Boton
                      disabled={
                        ocupado || !motivo.trim() || !ids.length || ids.length > vista.ranking.cupo
                      }
                      onClick={() => solicitar("seleccion", "POST")}
                    >
                      Confirmar selección
                    </Boton>
                  </div>
                </div>
              ) : null}
            </>
          ) : null}

          {vista.seleccionados.map((id) => (
            <p key={id} className="text-cuerpo font-semibold text-[var(--color-text-success)]">
              Seleccionada · {id}
            </p>
          ))}

          <h4 className="font-display text-cuerpo font-semibold text-[var(--color-text-primary)]">
            Lista de espera
          </h4>
          {!vista.espera.length ? (
            <p className="text-cuerpo text-[var(--color-text-secondary)]">
              No hay postulantes en lista de espera en este ciclo.
            </p>
          ) : null}
          {vista.espera.map((e) => (
            <p key={e.id} className="text-cuerpo text-[var(--color-text-secondary)]">
              {e.puesto}. {e.id} · Sale al comenzar el {e.vence}
            </p>
          ))}

          {coordinador && vista.puedeConfirmarEspera && vista.ranking && orden.length > 0 ? (
            <div className="grid gap-3 border-t border-[var(--color-border-default)] pt-3">
              <h5 className="font-semibold text-cuerpo text-[var(--color-text-primary)]">
                Orden propuesto para confirmar
              </h5>
              {orden.map((f, i) => (
                <div key={f.id} className="flex flex-wrap items-center gap-3 text-cuerpo">
                  <span>
                    {i + 1}. {f.id} · {f.total} puntos
                  </span>
                  {i > 0 && orden[i - 1].total === f.total ? (
                    <Boton
                      variante="secundario"
                      disabled={ocupado}
                      onClick={() => {
                        const copia = [...orden];
                        [copia[i - 1], copia[i]] = [copia[i], copia[i - 1]];
                        ordenar(copia);
                      }}
                    >
                      Subir en el empate
                    </Boton>
                  ) : null}
                </div>
              ))}
              <div>
                <Boton
                  disabled={ocupado || (!vista.seleccionados.length && orden.some((f) => f.empate))}
                  onClick={() => solicitar("lista-espera", "POST")}
                >
                  Confirmar lista de espera
                </Boton>
              </div>
            </div>
          ) : null}
        </>
      ) : null}
    </section>
  );
}
