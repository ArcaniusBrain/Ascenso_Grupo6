"use client";

import { Seleccion } from "./Seleccion";
import { Puntuaciones } from "./Puntuaciones";
import { useState } from "react";
import { Boton } from "@/components/ui/Boton";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff, ErrorApiAscenso } from "@/lib/bff/client";
import type { Caso } from "@/lib/evaluaciones";

const raiz = "/api/v1/evaluaciones";

function Asignacion({ caso, guardar }: {
  caso: Caso; guardar: (ids: string[], excepcion: boolean) => void;
}) {
  const [ids, setIds] = useState(caso.evaluadores.filter(e => e.vigente).map(e => e.usuarioId));
  const [excepcion, setExcepcion] = useState(caso.excepcion);
  if (!caso.evaluadores.length) return <p>Este programa aún no tiene comité evaluador.</p>;
  const nombre = (id?: string) => caso.evaluadores.find(e => e.usuarioId === id)?.nombre;
  return <div className="grid gap-3">
    {caso.aviso && <strong role="status">{caso.aviso}</strong>}
    {caso.historial.filter(a => a.reemplazaId).map(a =>
      <p key={a.id}>{nombre(a.usuarioId)} reemplazó a {nombre(caso.historial.find(b => b.id === a.reemplazaId)?.usuarioId)}.</p>)}
    {caso.evaluadores.map(e => <label key={e.usuarioId} className="flex items-center gap-3">
      <input type="checkbox" disabled={e.conflicto || e.vigente} checked={ids.includes(e.usuarioId)}
        onChange={ev => {
          setIds(ev.target.checked ? [...ids, e.usuarioId] : ids.filter(id => id !== e.usuarioId));
          setExcepcion(false);
        }} />
      {e.nombre}{e.conflicto ? " · Conflicto declarado" : e.vigente ? " · Asignación vigente" : ""}
    </label>)}
    {ids.length === 1 && <label className="flex items-center gap-3">
      <input type="checkbox" checked={excepcion} disabled={caso.excepcion}
        onChange={e => setExcepcion(e.target.checked)} />
      Autorizo la excepción de un solo evaluador bajo mi responsabilidad
    </label>}
    <Boton className="justify-self-start" disabled={ids.length === 0} onClick={() => guardar(ids, excepcion)}>
      Confirmar asignación
    </Boton>
  </div>;
}

export function BandejaEvaluacion({ coordinador, inicial }: { coordinador: boolean; inicial: Caso[] | null }) {
  const [casos, setCasos] = useState(inicial);
  const [ciclo, setCiclo] = useState("");
  const [confirmar, setConfirmar] = useState("");
  const [mensaje, setMensaje] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const [referencia, setReferencia] = useState("");
  const visibles = (casos ?? []).filter(c => !ciclo || c.cicloId === ciclo);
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
    } finally { setOcupado(false); }
  }
  function declarar(id: string) {
    return ejecutar(() => llamarApiBff(raiz + "/postulaciones/" + id + "/conflicto", { method: "POST" }),
      "Conflicto registrado. La restricción también se aplica a futuras postulaciones de esta persona.");
  }
  function accionConflicto(id: string) {
    return confirmar === id ? <div role="alert" className="grid gap-2">
      <p>La declaración es permanente y se aplica a todas las postulaciones de esta persona. ¿Deseas confirmarla?</p>
      <div className="flex flex-wrap gap-3">
        <Boton variante="peligro" onClick={() => declarar(id)}>Confirmar conflicto</Boton>
        <Boton variante="secundario" onClick={() => setConfirmar("")}>Cancelar</Boton>
      </div>
    </div> : <Boton variante="secundario" onClick={() => setConfirmar(id)}>Declarar conflicto de interés</Boton>;
  }
  return <SeccionPanel titulo={coordinador ? "Asignación de evaluadores" : "Mis evaluaciones"}
    accion={<Boton variante="secundario" cargando={ocupado} onClick={() => ejecutar()}>Actualizar</Boton>}>
    <fieldset disabled={ocupado} className="mt-5 grid min-w-0 gap-5">
      {mensaje && <p role="status">{mensaje}</p>}
      {!casos && !ocupado && <p>Actualiza la bandeja para consultar los casos vigentes.</p>}
      {casos && <>
        <label>Ciclo <select value={ciclo} onChange={e => { setCiclo(e.target.value); setConfirmar(""); }}
          className="rounded-md border p-2">
          <option value="">Todos los ciclos</option>
          {Array.from(new Map(casos.map(c => [c.cicloId, c.periodo]))).map(([id, periodo]) =>
            <option key={id} value={id}>{periodo} · {id.slice(0, 8)}</option>)}
        </select></label>
        <details>
          <summary className="cursor-pointer">Selección por ciclo para coordinación o jefatura</summary>
          <label>Identificador del ciclo
            <input className="block w-full rounded border p-2" value={ciclo}
              onChange={e => setCiclo(e.target.value.trim())} placeholder="Selecciona el ciclo arriba o indica su UUID" />
          </label>
          {/^[a-f0-9-]{36}$/i.test(ciclo) && <Seleccion key={ciclo} ciclo={ciclo} coordinador={coordinador} />}
        </details>
        {!visibles.some(c => c.enEvaluacion) && <p>{coordinador
          ? "No hay postulaciones en evaluación para asignar." : "No tienes postulaciones asignadas."}</p>}
        {visibles.map(c => <article key={c.postulacionId + c.version} className="grid gap-4 rounded-xl border p-5">
          <h2 className="font-display text-xl font-semibold">{c.carrera} · {c.periodo}</h2>
          <p className="break-all">Postulante {c.postulanteId}<br />Postulación {c.postulacionId}</p>
          {!c.enEvaluacion && <p>No elegible · Solo declaración de conflicto</p>}
          {c.conflictoPropio ? <p>Conflicto declarado. No puedes decidir sobre esta postulación.</p> : <>
            <div>{accionConflicto(c.postulacionId)}</div>
            {!coordinador && c.enEvaluacion && <Puntuaciones id={c.postulacionId} />}
            {coordinador && c.enEvaluacion && <Asignacion caso={c} guardar={(evaluadores, autorizarExcepcion) =>
              ejecutar(() => llamarApiBff(raiz + "/programas/" + c.programaId + "/asignaciones/" + c.postulacionId,
                { method: "PUT", body: { evaluadores, autorizarExcepcion, version: c.version } }), "Asignación guardada.")} />}
          </>}
        </article>)}
        <details>
          <summary className="cursor-pointer">Declarar antes de una asignación</summary>
          <label className="my-3 grid gap-2">Identificador de la postulación
            <input className="rounded-md border p-2" value={referencia} onChange={e => {
              setReferencia(e.target.value.trim()); setConfirmar("");
            }} />
          </label>
          {/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(referencia) && accionConflicto(referencia)}
        </details>
      </>}
    </fieldset>
  </SeccionPanel>;
}
