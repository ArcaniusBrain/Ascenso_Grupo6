"use client";

import { useCallback, useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { PanelLateral } from "@/components/reportes-academicos/PanelLateral";
import { CLASE_ENLACE_SECUNDARIO } from "@/components/reportes-academicos/TablaAlertas";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { llamarApiBff } from "@/lib/bff/client";
import type { CodigoEstudianteDto } from "@/lib/contratos/s5-reportes-academicos";
import type { FilaBecario } from "@/lib/reportes-academicos/presentacion";
import { falloDesdeError, reaccionarAError } from "@/lib/reportes-academicos/respuestas";

/**
 * Becarios de la universidad del enlace (RF-24 · HU-24.2, HU-24.3; design D5): nombre, programa, periodo y código de
 * estudiante, con «Abrir» y «Asignar código» o «Corregir código». La lista no tiene botón primario; el del panel es
 * «Guardar código». Al guardar se recarga la lista entera: el código vale para todas las becas de la persona (DDD-23).
 */
export function BecariosUniversidadVista({
  filas,
  alertasMatricula,
  avisoNombres,
}: {
  filas: FilaBecario[];
  alertasMatricula: string[];
  avisoNombres: string | null;
}) {
  const [seleccionado, setSeleccionado] = useState<FilaBecario | null>(null);
  const [guardado, setGuardado] = useState<string | null>(null);
  const cerrar = useCallback(() => setSeleccionado(null), []);

  return (
    <div className="flex flex-col gap-12">
      {alertasMatricula.length > 0 ? (
        <Aviso tono="alerta" titulo="Matrícula no reconocida">
          <ul className="flex list-disc flex-col gap-1 pl-5">
            {alertasMatricula.map((m, i) => (
              <li key={`${i}-${m}`}>{m}</li>
            ))}
          </ul>
        </Aviso>
      ) : null}

      <SeccionPanel titulo="Becarios">
        {avisoNombres ? (
          <Aviso tono="info" className="my-4">
            {avisoNombres}
          </Aviso>
        ) : null}
        {guardado ? (
          <Aviso tono="exito" className="my-4">
            {guardado}
          </Aviso>
        ) : null}
        <TablaResponsive<FilaBecario>
          titulo="Becarios de la universidad"
          filas={filas}
          claveFila={(f) => f.becaId}
          vacio="Tu universidad todavía no tiene becarios en seguimiento."
          columnas={[
            { id: "nombre", encabezado: "Becario", celda: (f) => f.nombre, principal: true },
            { id: "programa", encabezado: "Programa", celda: (f) => f.programa, anchoRem: 13 },
            { id: "periodo", encabezado: "Periodo de la beca", celda: (f) => f.periodo, anchoRem: 9 },
            {
              id: "codigo",
              encabezado: "Código de estudiante",
              celda: (f) => (f.tieneCodigo ? f.codigo : <span className="text-[var(--color-text-muted)]">{f.codigo}</span>),
              anchoRem: 11,
            },
          ]}
          acciones={(f) => (
            <div className="flex flex-wrap justify-end gap-2">
              <Link href={f.enlaceDetalle} className={CLASE_ENLACE_SECUNDARIO}>
                Abrir
              </Link>
              <Boton
                variante="secundario"
                onClick={() => {
                  setGuardado(null);
                  setSeleccionado(f);
                }}
              >
                {f.accionCodigo}
              </Boton>
            </div>
          )}
        />
      </SeccionPanel>

      <PanelCodigoEstudiante
        fila={seleccionado}
        onCerrar={cerrar}
        onGuardado={(codigo) => {
          setSeleccionado(null);
          setGuardado(`Código de estudiante ${codigo} guardado.`);
        }}
      />
    </div>
  );
}

function PanelCodigoEstudiante({
  fila,
  onCerrar,
  onGuardado,
}: {
  fila: FilaBecario | null;
  onCerrar: () => void;
  onGuardado: (codigo: string) => void;
}) {
  const router = useRouter();
  const [codigo, setCodigo] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [abiertoPara, setAbiertoPara] = useState<string | null>(null);

  // Al abrir el panel para otra fila se parte del código actual (o vacío).
  if (fila && abiertoPara !== fila.becaId) {
    setAbiertoPara(fila.becaId);
    setCodigo(fila.tieneCodigo ? fila.codigo : "");
    setError(null);
  }
  if (!fila && abiertoPara !== null) {
    setAbiertoPara(null);
  }

  async function guardar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!fila) {
      return;
    }
    setEnviando(true);
    setError(null);
    try {
      const resp = await llamarApiBff<CodigoEstudianteDto>(
        `/api/v1/seguimiento/universidad/becarios/${encodeURIComponent(fila.becaId)}/codigo-estudiante`,
        { method: "PUT", body: { codigoEstudiante: codigo } }
      );
      onGuardado(resp.codigoEstudiante);
      router.refresh();
    } catch (err) {
      const reaccion = reaccionarAError(falloDesdeError(err, "No se pudo guardar el código de estudiante."));
      if (reaccion.tipo === "iniciarSesion") {
        router.push("/login");
        return;
      }
      // 409 «ya está asignado» o 422 «Indica el código»: el código anterior se conserva (HU-24.3).
      setError(reaccion.mensaje);
    } finally {
      setEnviando(false);
    }
  }

  const formularioId = "formulario-codigo-estudiante";

  return (
    <PanelLateral
      abierto={fila !== null}
      onCerrar={onCerrar}
      titulo={fila?.accionCodigo ?? "Código de estudiante"}
      ocupado={enviando}
      pie={
        <>
          <Boton variante="secundario" anchoCompleto onClick={onCerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" form={formularioId} anchoCompleto cargando={enviando}>
            Guardar código
          </Boton>
        </>
      }
    >
      {fila ? (
        <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
          <FilaDato etiqueta="Becario" valor={fila.nombre} />
          <FilaDato etiqueta="Programa" valor={fila.programa} />
          <FilaDato etiqueta="Código actual" valor={fila.codigo} />
        </div>
      ) : null}
      <form id={formularioId} noValidate onSubmit={guardar} className="flex flex-col gap-4">
        <Campo
          etiqueta="Código de estudiante"
          autoComplete="off"
          maxLength={50}
          value={codigo}
          onChange={(e) => setCodigo(e.target.value)}
          ayuda="Es el código con el que la universidad envía los reportes por la integración. Vale para todas las becas de la persona en tu universidad."
        />
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </form>
    </PanelLateral>
  );
}
