"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { HubConnectionBuilder, HttpTransportType } from "@microsoft/signalr";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { mostrar, suscribir, type Panel } from "@/lib/indicadores";

function monto(valor: number | null, moneda: string | null) {
  return valor == null ? "Sin datos" : valor.toLocaleString("es-VE", { minimumFractionDigits: 2 }) + " " + moneda;
}

export function ContenidoPanel({ panel, error }: { panel: Panel | null; error: string }) {
  if (error) return <p className="py-5" role="alert">{error}</p>;
  if (!panel) return <p role="status">Cargando indicadores…</p>;
  const datos = panel.indicadores;
  const fecha = panel.actualizadoEnUtc && new Date(panel.actualizadoEnUtc).toLocaleString("es-VE", { timeZone: "America/Caracas" });
  const tarjeta = "rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-5";
  return <>
    <p className="py-3 text-pequeno text-[var(--color-text-secondary)]">
      {fecha ? "Última actualización de la proyección · " + fecha + " (Caracas)" : "Sin eventos proyectados"}
    </p>
    <div className="grid gap-4 md:grid-cols-2">
      <article className={tarjeta}>
        <h3 className="font-display text-xl font-semibold">Postulantes activos por ciclo</h3>
        <p className="my-3">{mostrar(datos.postulantesActivos)}</p>
        {panel.ciclos.map(c => <p key={c.cicloId} className="break-words text-pequeno">
          {c.codigoPeriodo} · Cierre {c.cierre} · Programa {c.programaId} · Ciclo {c.cicloId}
        </p>)}
        <small>S3 · Postulación y evaluación</small>
      </article>
      <article className={tarjeta}>
        <h3 className="font-display text-xl font-semibold">Tasa de aprobación</h3>
        <p className="my-3">{mostrar(datos.tasaAprobacion)}</p>
        <small>S3 y S4 · Postulaciones y adjudicaciones</small>
      </article>
      <article className={tarjeta}>
        <h3 className="font-display text-xl font-semibold">Presupuesto ejecutado y disponible</h3>
        <p className="text-pequeno">S2 y S4 · Acumulado por programa</p>
        {!datos.presupuestos.length && <p className="mt-4">Sin datos financieros</p>}
        {datos.presupuestos.map(p => <section key={p.programaId} className="mt-4 border-t border-[var(--color-border-default)] pt-3">
          <h4 className="break-all text-pequeno">Programa {p.programaId}</h4>
          <dl className="mt-2 grid gap-3 sm:grid-cols-2">
            <div><dt>Ejecutado</dt><dd className="font-semibold tabular-nums">{monto(p.ejecutado, p.moneda)}</dd></div>
            <div><dt>Disponible</dt><dd className="font-semibold tabular-nums">{monto(p.disponible, p.moneda)}</dd></div>
          </dl>
          {p.estado !== "DISPONIBLE" && <p>Información financiera incompleta</p>}
        </section>)}
      </article>
      <article className={tarjeta}>
        <h3 className="font-display text-xl font-semibold">Becarios en riesgo de incumplimiento</h3>
        <p className="my-3">{mostrar(datos.becariosEnRiesgo)}</p>
        <small>S5 · Seguimiento académico</small>
      </article>
    </div>
  </>;
}

export function PanelDireccion() {
  const [panel, actualizar] = useState<Panel | null>(null);
  const [error, informar] = useState("");
  const [conectado, conectar] = useState(false);
  const consulta = useRef<AbortController | null>(null);
  const leer = useCallback(async () => {
    consulta.current?.abort();
    const control = new AbortController();
    consulta.current = control;
    try {
      const res = await fetch("/api/bff/api/v1/indicadores", { cache: "no-store", signal: control.signal });
      if (!res.ok) throw new Error(res.status === 403 || res.status === 401 ? "Acceso denegado" : "Consulta fallida");
      const datos: Panel = await res.json();
      if (!control.signal.aborted) { actualizar(datos); informar(""); }
    } catch (e) {
      if (!control.signal.aborted) {
        actualizar(null);
        informar(e instanceof Error && e.message === "Acceso denegado" ? e.message : "No se pudo consultar el panel. Vuelve a intentarlo.");
      }
    }
  }, []);
  useEffect(() => {
    void leer();
    const hub = new HubConnectionBuilder()
      .withUrl("/api/indicadores", { transport: HttpTransportType.LongPolling })
      .withAutomaticReconnect().build();
    const salir = suscribir(hub, leer, conectar);
    return () => { salir(); consulta.current?.abort(); };
  }, [leer]);
  return <SeccionPanel titulo="Indicadores de gestión" accion={
    <button className="font-semibold underline" onClick={leer}>Actualizar</button>}>
    <p role="status" className="text-pequeno">{conectado ? "Conectado al panel" : "Actualización en vivo desconectada · Reconectando…"}</p>
    <ContenidoPanel panel={panel} error={error} />
  </SeccionPanel>;
}
