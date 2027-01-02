"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { HubConnectionBuilder, HttpTransportType, LogLevel } from "@microsoft/signalr";
import { RefreshCw } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { mostrar, suscribir, type Panel } from "@/lib/indicadores";

function monto(valor: number | null, moneda: string | null) {
  return valor == null
    ? "Sin datos"
    : valor.toLocaleString("es-VE", { minimumFractionDigits: 2 }) + " " + moneda;
}

export function ContenidoPanel({
  panel,
  error,
  nombresProgramas = {},
}: {
  panel: Panel | null;
  error: string;
  nombresProgramas?: Record<string, string>;
}) {
  if (error) {
    return (
      <div className="pt-4">
        <Aviso tono="peligro">{error}</Aviso>
      </div>
    );
  }

  if (!panel) {
    return (
      <p role="status" className="py-10 text-cuerpo text-[var(--color-text-secondary)]">
        Cargando indicadores…
      </p>
    );
  }

  const datos = panel.indicadores;
  const fecha =
    panel.actualizadoEnUtc &&
    new Date(panel.actualizadoEnUtc).toLocaleString("es-VE", { timeZone: "America/Caracas" });
  const tarjeta =
    "flex flex-col justify-between rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-6";

  return (
    <div className="flex flex-col gap-5 pt-3">
      <p className="text-pequeno text-[var(--color-text-secondary)]">
        {fecha
          ? "Última actualización de la proyección · " + fecha + " (Caracas)"
          : "Sin eventos proyectados"}
      </p>

      <div className="grid gap-5 md:grid-cols-2">
        <article className={tarjeta}>
          <div>
            <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
              Postulantes activos por ciclo
            </h3>
            <p className="my-3 font-display text-h1 font-bold text-[var(--color-text-brand)]">
              {mostrar(datos.postulantesActivos)}
            </p>
            {panel.ciclos.length > 0 ? (
              <div className="mt-2 divide-y divide-[var(--color-border-default)] border-t border-[var(--color-border-default)]">
                {panel.ciclos.map((c) => {
                  const nombreProg = nombresProgramas[c.programaId] ?? `Programa ${c.programaId}`;
                  return (
                    <p
                      key={c.cicloId}
                      className="py-2 text-pequeno leading-[1.25rem] text-[var(--color-text-secondary)]"
                    >
                      <span className="font-semibold text-[var(--color-text-primary)]">
                        {nombreProg}
                      </span>{" "}
                      · Periodo {c.codigoPeriodo} · Cierre {c.cierre}
                    </p>
                  );
                })}
              </div>
            ) : null}
          </div>
          <small className="mt-4 block text-pequeno text-[var(--color-text-muted)]">
            S3 · Postulación y evaluación
          </small>
        </article>

        <article className={tarjeta}>
          <div>
            <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
              Tasa de aprobación
            </h3>
            <p className="my-3 font-display text-h1 font-bold text-[var(--color-text-brand)]">
              {mostrar(datos.tasaAprobacion)}
            </p>
          </div>
          <small className="mt-4 block text-pequeno text-[var(--color-text-muted)]">
            S3 y S4 · Postulaciones y adjudicaciones
          </small>
        </article>

        <article className={tarjeta}>
          <div>
            <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
              Presupuesto ejecutado y disponible
            </h3>
            <p className="mt-1 text-pequeno text-[var(--color-text-muted)]">
              S2 y S4 · Acumulado por programa
            </p>

            {!datos.presupuestos.length ? (
              <p className="mt-4 text-cuerpo text-[var(--color-text-secondary)]">
                Sin datos financieros
              </p>
            ) : null}

            {datos.presupuestos.map((p) => {
              const nombreProg = nombresProgramas[p.programaId] ?? `Programa ${p.programaId}`;
              return (
                <section
                  key={p.programaId}
                  className="mt-4 border-t border-[var(--color-border-default)] pt-4"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h4 className="font-semibold text-cuerpo text-[var(--color-text-primary)]">
                      {nombreProg}
                    </h4>
                    {p.estado !== "DISPONIBLE" ? (
                      <Estado texto="Información financiera incompleta" tono="alerta" />
                    ) : null}
                  </div>
                  <dl className="mt-2.5 grid gap-3 sm:grid-cols-2">
                    <div>
                      <dt className="text-pequeno text-[var(--color-text-muted)]">Ejecutado</dt>
                      <dd className="font-display text-h2 font-semibold tabular-nums text-[var(--color-text-primary)]">
                        {monto(p.ejecutado, p.moneda)}
                      </dd>
                    </div>
                    <div>
                      <dt className="text-pequeno text-[var(--color-text-muted)]">Disponible</dt>
                      <dd className="font-display text-h2 font-semibold tabular-nums text-[var(--color-text-success)]">
                        {monto(p.disponible, p.moneda)}
                      </dd>
                    </div>
                  </dl>
                </section>
              );
            })}
          </div>
        </article>

        <article className={tarjeta}>
          <div>
            <h3 className="font-display text-h2 font-semibold text-[var(--color-text-primary)]">
              Becarios en riesgo de incumplimiento
            </h3>
            <p className="my-3 font-display text-h1 font-bold text-[var(--color-text-brand)]">
              {mostrar(datos.becariosEnRiesgo)}
            </p>
          </div>
          <small className="mt-4 block text-pequeno text-[var(--color-text-muted)]">
            S5 · Seguimiento académico
          </small>
        </article>
      </div>
    </div>
  );
}

export function PanelDireccion({
  nombresProgramas = {},
}: {
  nombresProgramas?: Record<string, string>;
}) {
  const [panel, actualizar] = useState<Panel | null>(null);
  const [error, informar] = useState("");
  const [conectado, conectar] = useState(false);
  const [cargando, setCargando] = useState(false);
  const consulta = useRef<AbortController | null>(null);

  const leer = useCallback(async () => {
    consulta.current?.abort();
    const control = new AbortController();
    consulta.current = control;
    setCargando(true);
    try {
      const res = await fetch("/api/bff/api/v1/indicadores", {
        cache: "no-store",
        signal: control.signal,
      });
      if (!res.ok) {
        throw new Error(res.status === 403 || res.status === 401 ? "Acceso denegado" : "Consulta fallida");
      }
      const datos: Panel = await res.json();
      if (!control.signal.aborted) {
        actualizar(datos);
        informar("");
      }
    } catch (e) {
      if (!control.signal.aborted) {
        actualizar(null);
        informar(
          e instanceof Error && e.message === "Acceso denegado"
            ? e.message
            : "No se pudo consultar el panel. Vuelve a intentarlo."
        );
      }
    } finally {
      if (!control.signal.aborted) {
        setCargando(false);
      }
    }
  }, []);

  useEffect(() => {
    void leer();
    const hub = new HubConnectionBuilder()
      .withUrl("/api/indicadores", { transport: HttpTransportType.LongPolling })
      .configureLogging(LogLevel.None)
      .withAutomaticReconnect()
      .build();
    const salir = suscribir(hub, leer, conectar);
    return () => {
      salir();
      consulta.current?.abort();
    };
  }, [leer]);

  return (
    <SeccionPanel
      titulo="Resumen operativo en tiempo real"
      accion={
        <div className="flex flex-wrap items-center gap-3">
          <div role="status">
            <Estado
              texto={
                conectado
                  ? "Conectado en tiempo real"
                  : "Reconectando canal en vivo…"
              }
              tono={conectado ? "exito" : "alerta"}
            />
          </div>
          <Boton
            variante="secundario"
            cargando={cargando}
            icono={<RefreshCw className="size-4" aria-hidden="true" />}
            onClick={leer}
          >
            Actualizar
          </Boton>
        </div>
      }
    >
      <ContenidoPanel panel={panel} error={error} nombresProgramas={nombresProgramas} />
    </SeccionPanel>
  );
}
