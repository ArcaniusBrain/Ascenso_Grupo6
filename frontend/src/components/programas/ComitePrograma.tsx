"use client";

import { useState } from "react";
import { Boton } from "@/components/ui/Boton";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { ErrorApiAscenso, llamarApiBff } from "@/lib/bff/client";
import type { Comite, Directorio, Evaluador } from "@/lib/contratos/s3-comites";

export function AccesoComite({ programaId, roles, programasAsignados }: {
  programaId: string; roles: string[]; programasAsignados?: string[];
}) {
  if (!roles.includes("COORDINADOR")) return null;
  if (!programasAsignados?.some(id => id.toLowerCase() === programaId.toLowerCase()))
    return <SeccionPanel titulo="Comité evaluador"><p>No tienes permiso para gestionar este programa.</p></SeccionPanel>;
  return <ComitePrograma key={programaId} programaId={programaId} />;
}

export function ComposicionComite({ actual }: { actual: Comite }) {
  return <>
    <ul>{actual.miembros.map(m => <li key={m.usuarioId}>{m.nombre} {m.esJefatura && <strong>· Jefatura</strong>}</li>)}</ul>
    <p>Última modificación por {actual.autor} el {new Date(actual.modificadoEnUtc).toLocaleString("es-VE", { timeZone: "America/Caracas" })} (UTC-4)</p>
  </>;
}

function ComitePrograma({ programaId }: { programaId: string }) {
  const [actual, setActual] = useState<Comite>();
  const [candidatos, setCandidatos] = useState<Evaluador[]>();
  const [miembros, setMiembros] = useState<Evaluador[]>([]);
  const [elegido, setElegido] = useState("");
  const [jefatura, setJefatura] = useState("");
  const [mensaje, setMensaje] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const ruta = `/api/v1/evaluaciones/programas/${programaId}/comite`;

  async function ejecutar(guardar: boolean) {
    setOcupado(true);
    setMensaje("");
    try {
      const resultado = await llamarApiBff<Comite | undefined>(ruta, guardar ? {
        method: "POST",
        body: { miembros: miembros.map(({ usuarioId }) => ({ usuarioId, esJefatura: usuarioId === jefatura })) },
      } : { cache: "no-store" });
      if (resultado) {
        setActual(resultado);
        setCandidatos(undefined);
      } else {
        const datos = await llamarApiBff<Directorio>(`/api/v1/usuarios/evaluadores/${programaId}`, { cache: "no-store" });
        setCandidatos(datos.evaluadores);
      }
    } catch (error) {
      if (error instanceof ErrorApiAscenso && [403, 409].includes(error.status)) setCandidatos(undefined);
      setMensaje(error instanceof Error ? error.message : "No se pudo consultar el comité.");
    } finally {
      setOcupado(false);
    }
  }

  function agregar() {
    const persona = candidatos?.find(p => p.usuarioId === elegido);
    if (!persona) return;
    if (miembros.some(m => m.usuarioId === elegido)) {
      setMensaje(`${persona.nombre} ya forma parte de este comité.`);
      return;
    }
    setMiembros([...miembros, persona]);
    setElegido("");
    setMensaje("");
  }

  return (
    <SeccionPanel titulo="Comité evaluador">
      <div className="flex flex-col items-start gap-4 py-5">
        {!actual && !candidatos && (
          <Boton variante="secundario" type="button" cargando={ocupado} onClick={() => ejecutar(false)}>
            Consultar comité
          </Boton>
        )}
        {actual && <ComposicionComite actual={actual} />}
        {candidatos && <fieldset disabled={ocupado} className="flex w-full flex-col gap-4">
          <legend className="mb-3">Este programa aún no tiene comité evaluador.</legend>
          {candidatos.length === 0 ? <p>No hay evaluadores habilitados.</p> : <>
            <div className="flex flex-wrap gap-3">
              <select aria-label="Evaluador" className="rounded-md border p-2" value={elegido} onChange={e => setElegido(e.target.value)}>
                <option value="">Selecciona un evaluador</option>
                {candidatos.map(p => <option key={p.usuarioId} value={p.usuarioId}>{p.nombre}</option>)}
              </select>
              <Boton type="button" variante="secundario" disabled={!elegido} onClick={agregar}>Agregar</Boton>
            </div>
            {miembros.length > 0 && <p>Designa a un miembro del comité como jefatura.</p>}
            {miembros.map(m => <div className="flex items-center justify-between border-b py-2" key={m.usuarioId}>
              <label><input type="radio" name="jefatura" checked={jefatura === m.usuarioId}
                onChange={() => setJefatura(m.usuarioId)} /> {m.nombre}</label>
              <Boton type="button" variante="terciario" onClick={() => {
                setMiembros(miembros.filter(p => p.usuarioId !== m.usuarioId));
                if (jefatura === m.usuarioId) setJefatura("");
              }}>Quitar</Boton>
            </div>)}
            <Boton type="button" className="self-start" cargando={ocupado} onClick={() => ejecutar(true)}>Guardar comité</Boton>
          </>}
        </fieldset>}
        {mensaje && <p role="alert">{mensaje}</p>}
      </div>
    </SeccionPanel>
  );
}
