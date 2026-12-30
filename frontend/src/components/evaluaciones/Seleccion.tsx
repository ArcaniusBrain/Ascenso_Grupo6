"use client";

import { useState } from "react";
import { llamarApiBff } from "@/lib/bff/client";
import { Boton } from "@/components/ui/Boton";

type Fila = { id: string; puesto: number; total: number; discrepancia: boolean | null; dentro: boolean; empate: boolean };
export type Vista = {
  ranking: { cupo: number; insuficiente: boolean; filas: Fila[] } | null;
  pendientes: Record<string, string>;
  seleccionados: string[];
  espera: { id: string; puesto: number; vence: string }[];
  revision: string;
  puedeConfirmarEspera: boolean;
};

export function Seleccion({ ciclo, coordinador, inicial }: { ciclo: string; coordinador: boolean; inicial?: Vista }) {
  const [vista, ver] = useState(inicial);
  const [mensaje, informar] = useState("");
  const [ocupado, esperar] = useState(false);
  const [ids, elegir] = useState<string[]>([]);
  const [motivo, justificar] = useState("");
  const [orden, ordenar] = useState<Fila[]>([]);
  const [operacion, guardar] = useState<string>();
  const raiz = "/api/v1/ciclos/" + ciclo + "/";
  async function solicitar(ruta: string, method = "GET") {
    if (method === "POST" && ruta !== "consolidar" &&
        !window.confirm(ruta === "seleccion" ? "¿Confirmar la selección definitiva?" : "¿Fijar el orden de espera?")) return;
    esperar(true);
    informar("");
    try {
      const correlationId = operacion ?? crypto.randomUUID();
      guardar(correlationId);
      const body = ruta === "seleccion" ? { seleccionados: ids, justificacion: motivo, revision: vista?.revision, correlationId } :
        ruta === "lista-espera" && method === "POST" ? { revision: vista?.revision, orden: orden.map(f => f.id) } : undefined;
      const datos = await llamarApiBff<Vista>(raiz + ruta, { method, body, cache: "no-store" });
      ver(datos);
      ordenar(datos.ranking?.filas.filter(f => !datos.seleccionados.includes(f.id) &&
        (datos.seleccionados.length > 0 || !f.dentro)) ?? []);
      elegir([]);
      guardar(undefined);
      justificar("");
      if (method === "POST") informar(ruta === "consolidar" ? "Consolidación revisada. Consulta el ranking." :
        ruta === "seleccion" ? "Selección registrada." : "Lista de espera consultada tras la confirmación.");
    } catch (e) {
      informar((e as Error).message);
      if ([401, 403, 409].includes((e as {status: number}).status)) ver(undefined);
    } finally { esperar(false); }
  }
  return <section className="grid gap-4 rounded-xl border p-5">
    <h2 className="font-display text-xl font-semibold">Selección del ciclo</h2>
    <div className="flex flex-wrap gap-2">
      {coordinador && <Boton disabled={ocupado} onClick={() => solicitar("consolidar", "POST")}>Consolidar pendientes</Boton>}
      <Boton disabled={ocupado} onClick={() => solicitar("ranking")}>Consultar ranking</Boton>
      <Boton variante="secundario" disabled={ocupado} onClick={() => solicitar("lista-espera")}>Consultar espera</Boton>
    </div>
    <p role="status">{mensaje}</p>
    {vista && <>
      {Object.entries(vista.pendientes).map(([id, texto]) => <p key={id}>{id} · Pendiente de consolidar · {texto}</p>)}
      {vista.ranking && <>
        {vista.ranking.filas.length > 0 && <p>Cupo efectivo para esta consulta · {vista.ranking.cupo}</p>}
        {vista.ranking.insuficiente && <p role="alert">Presupuesto insuficiente para el cupo: requiere resolución (HU-10.1)</p>}
        {!vista.ranking.filas.length && <p>No hay postulaciones con puntuación consolidada en este ciclo.</p>}
        {vista.ranking.filas.map(f => <label className="flex flex-wrap items-center gap-2" key={f.id}>
          {!vista.seleccionados.length && <input type="checkbox" disabled={ocupado} checked={ids.includes(f.id)}
            onChange={e => elegir(e.target.checked ? [...ids, f.id] : ids.filter(x => x !== f.id))} />}
          {f.puesto}. {f.id} · {f.total} puntos · {f.empate ? "Empate en el corte" : f.dentro ? "Dentro del cupo" : "Fuera del cupo"}
          {f.discrepancia === true && <strong>Diferencia grande entre evaluadores: revisar para desempate</strong>}
          {f.discrepancia === null && <span>Discrepancia pendiente de criterio</span>}
        </label>)}
        {!vista.seleccionados.length && vista.ranking.filas.length > 0 && <>
          <label>Justificación de la decisión
            <textarea className="block w-full rounded border p-2" value={motivo} onChange={e => justificar(e.target.value)} />
          </label>
          <Boton disabled={ocupado || !motivo.trim() || !ids.length || ids.length > vista.ranking.cupo}
            onClick={() => solicitar("seleccion", "POST")}>Confirmar selección</Boton>
        </>}
      </>}
      {vista.seleccionados.map(id => <p key={id}>Seleccionada · {id}</p>)}
      <h3>Lista de espera</h3>
      {!vista.espera.length && <p>No hay postulantes en lista de espera en este ciclo.</p>}
      {vista.espera.map(e => <p key={e.id}>{e.puesto}. {e.id} · Sale al comenzar el {e.vence}</p>)}
      {coordinador && vista.puedeConfirmarEspera && vista.ranking && orden.length > 0 && <>
        <h4>Orden propuesto para confirmar</h4>
        {orden.map((f, i) => <div key={f.id}>{i + 1}. {f.id} · {f.total} puntos
          {i > 0 && orden[i - 1].total === f.total && <Boton variante="secundario" disabled={ocupado}
            onClick={() => {
              const copia = [...orden];
              [copia[i - 1], copia[i]] = [copia[i], copia[i - 1]];
              ordenar(copia);
            }}>Subir en el empate</Boton>}
        </div>)}
        <Boton disabled={ocupado || (!vista.seleccionados.length && orden.some(f => f.empate))}
          onClick={() => solicitar("lista-espera", "POST")}>Confirmar lista de espera</Boton>
      </>}
    </>}
  </section>;
}