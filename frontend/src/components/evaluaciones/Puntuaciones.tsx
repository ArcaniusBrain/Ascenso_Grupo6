"use client";

import { useState } from "react";
import { Boton } from "@/components/ui/Boton";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";

type Criterio = { id: string; nombre: string; minimo: number; maximo: number; peso: number };
type Rubrica = { id: string; version: number; criterios: Criterio[] };
type Nota = { criterioId: string; puntos: number; comentario: string | null };
type Registro = { version: number; enviadaUtc: string | null; puntuaciones: Nota[]; observaciones: string | null };
type Ficha = { rubrica: Rubrica; cierreRevision: string; cerrado: boolean; propia: Registro | null; ajenas: { puntuaciones: Pick<Nota, "criterioId" | "puntos">[] }[] };
type Periodo = { cicloId: string; programaId: string; periodo: string; version: number; fechaCierre: string;
  cierreRevision: string | null; rubrica: Rubrica | null };

export function PeriodosEvaluacion({ inicial }: { inicial: Periodo[] | null }) {
  const [lista, actualizar] = useState(inicial);
  const [estado, informar] = useState("");
  const [ocupado, esperar] = useState(false);
  async function abrir(c: Periodo, fecha: string) {
    esperar(true);
    try {
      const abierto = await llamarApiBff<Periodo>("/api/v1/ciclos/" + c.cicloId + "/abrir-evaluacion", {
        method: "POST", body: { version: c.version, cierreRevision: fecha + "T23:59:59-04:00" }
      });
      actualizar(lista?.map(x => x.cicloId === c.cicloId ? abierto : x) ?? []);
      informar("Periodo abierto. La rúbrica del ciclo quedó fijada.");
    } catch (e) { informar((e as Error).message); } finally { esperar(false); }
  }
  return <SeccionPanel titulo="Periodos de evaluación">
    <p role="status">{estado}</p>
    {!lista ? "No se pudieron consultar los ciclos." : !lista.length ? "No hay ciclos." : lista.map(c =>
      <article key={c.cicloId}>
        <h3>{c.periodo} · Programa {c.programaId}</h3>
        <p>Cierre de convocatoria {c.fechaCierre}</p>
        {c.rubrica ? <p>Rúbrica v{c.rubrica.version} · Cierre de revisión {c.cierreRevision} (UTC−4)</p> :
          <form onSubmit={e => {
            e.preventDefault();
            const fecha = String(new FormData(e.currentTarget).get("fecha"));
            if (window.confirm("¿Abrir la evaluación y fijar definitivamente la rúbrica del ciclo?")) void abrir(c, fecha);
          }}>
            <label>Cierre de revisión (UTC−4) <input name="fecha" type="date" required /></label>
            <Boton type="submit" disabled={ocupado}>Abrir evaluación</Boton>
          </form>}
      </article>)}
  </SeccionPanel>;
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
      if ([401, 403].includes((e as {status: number}).status)) mostrar(null);
      informar((e as Error).message);
    } finally { esperar(false); }
  }
  const bloqueado = ocupado || ficha?.cerrado || !!ficha?.propia?.enviadaUtc;
  return <section>
    <p role="status">{estado}</p>
    {!ficha ? <Boton disabled={ocupado} onClick={() => solicitar()}>Consultar evaluación</Boton> :
      <form onSubmit={e => {
        e.preventDefault();
        const enviar = (e.nativeEvent as SubmitEvent).submitter?.getAttribute("value") === "enviar";
        const campos = new FormData(e.currentTarget);
        const puntuaciones: Nota[] = [];
        for (const c of ficha.rubrica.criterios) {
          const valor = campos.get(c.id);
          const comentario = String(campos.get("comentario-" + c.id) ?? "");
          if (valor === "" || valor === null) {
            if (enviar || comentario.trim()) return informar("Falta puntuar: " + c.nombre + ".");
          } else puntuaciones.push({ criterioId: c.id, puntos: Number(valor), comentario });
        }
        if (enviar && !window.confirm("¿Enviar tu evaluación definitiva?")) return;
        void solicitar({ rubricaAplicadaId: ficha.rubrica.id, version: ficha.propia?.version ?? 0,
          puntuaciones, observaciones: campos.get("observaciones"), enviar });
      }}>
        <h3>Rúbrica v{ficha.rubrica.version} · {ficha.propia?.enviadaUtc ? "Enviada" : "Borrador"}</h3>
        <p>{ficha.cerrado ? "Periodo cerrado" : "Cierre de revisión"} · {ficha.cierreRevision} (UTC−4)</p>
        <fieldset disabled={bloqueado}>
          {ficha.rubrica.criterios.map(c => {
            const n = ficha.propia?.puntuaciones.find(p => p.criterioId === c.id);
            return <fieldset key={c.id}>
              <legend>{c.nombre} · {c.peso} %</legend>
              <label>Puntos ({c.minimo} a {c.maximo}) <input type="number" step="any" name={c.id}
                min={c.minimo} max={c.maximo} defaultValue={n?.puntos} /></label>
              <label>Comentario <textarea name={"comentario-" + c.id} defaultValue={n?.comentario ?? ""} /></label>
            </fieldset>;
          })}
          <label>Observaciones <textarea name="observaciones" defaultValue={ficha.propia?.observaciones ?? ""} /></label>
          {!ficha.cerrado && !ficha.propia?.enviadaUtc && <>
            <Boton type="submit" variante="secundario">Guardar borrador</Boton>
            <Boton type="submit" value="enviar">Enviar evaluación</Boton>
          </>}
        </fieldset>
        {ficha.cerrado && ficha.ajenas.map((a, i) => <section key={i}>
          <h4>Evaluación {i + 1} del comité</h4>
          {a.puntuaciones.map(n => <p key={n.criterioId}>{ficha.rubrica.criterios.find(c => c.id === n.criterioId)?.nombre} · {n.puntos}</p>)}
        </section>)}
      </form>}
  </section>;
}