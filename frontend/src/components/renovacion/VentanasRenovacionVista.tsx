"use client";

import { useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import type {
  BecasSinSolicitudDto,
  DefinirVentanaRenovacionCuerpo,
  ExcepcionRenovacionDto,
  VentanaRenovacionDto,
} from "@/lib/contratos/s4-renovacion";
import { vistaBecasSinSolicitud, type FilaBecaSinSolicitud } from "@/lib/renovacion/becasSinSolicitud";
import { estadoVentana } from "@/lib/renovacion/etiquetas";
import { formatearFechaCorta } from "@/lib/formato";
import { ejecutarOperacion, siguienteOperacionId } from "@/lib/renovacion/operacion";
import { cuerpoExcepcion, rutaExcepcion } from "@/lib/renovacion/resolucion";
import { formatearCierre } from "@/lib/renovacion/vistaRenovacion";

function nuevoId(): string {
  return crypto.randomUUID();
}

/** Selectores de programa (los asignados) y periodo (calendario de S2); la consulta la hace el servidor. */
export function SelectorVentana({
  programas,
  periodos,
  programa,
  periodo,
}: {
  programas: { valor: string; etiqueta: string }[];
  periodos: { valor: string; etiqueta: string }[];
  programa: string | null;
  periodo: string | null;
}) {
  const router = useRouter();
  const params = useSearchParams();

  function cambiar(clave: "programa" | "periodo", valor: string) {
    const siguiente = new URLSearchParams(params.toString());
    if (valor) {
      siguiente.set(clave, valor);
    } else {
      siguiente.delete(clave);
    }
    router.push(`?${siguiente.toString()}`);
  }

  return (
    <div className="flex flex-col gap-4 md:flex-row">
      <CampoSelect
        etiqueta="Programa"
        className="md:max-w-sm"
        value={programa ?? ""}
        onChange={(e) => cambiar("programa", e.target.value)}
        placeholder={programa ? undefined : "Elige un programa"}
        opciones={programas}
      />
      <CampoSelect
        etiqueta="Periodo a renovar"
        className="md:max-w-[14rem]"
        value={periodo ?? ""}
        onChange={(e) => cambiar("periodo", e.target.value)}
        placeholder={periodo ? undefined : "Elige un periodo"}
        opciones={periodos}
      />
    </div>
  );
}

/** La ventana definida (HU-26.1 E1 y E10). */
export function DatosVentana({ ventana, nota }: { ventana: VentanaRenovacionDto; nota?: string | null }) {
  return (
    <SeccionPanel titulo={`Ventana para ${ventana.codigoPeriodo}`}>
      {nota ? (
        <Aviso tono="info" className="mt-4">
          {nota}
        </Aviso>
      ) : null}
      <FilaDato conBorde etiqueta="Abre" valor={formatearFechaCorta(ventana.apertura)} />
      <FilaDato conBorde etiqueta="Cierra" valor={formatearCierre(ventana.cierre)} />
      <FilaDato etiqueta="Estado" valor={<Estado {...estadoVentana(ventana.estadoVentana)} />} />
    </SeccionPanel>
  );
}

/**
 * Formulario de la ventana (HU-26.1 pasos 1 a 4) con «Guardar ventana», la única acción primaria de la vista. Las fechas
 * se eligen como día (UTC-4 hasta las 23:59, R20) y S4 valida su coherencia (E2).
 */
export function FormularioVentana({ programaId, codigoPeriodo }: { programaId: string; codigoPeriodo: string }) {
  const router = useRouter();
  const [apertura, setApertura] = useState("");
  const [cierre, setCierre] = useState("");
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [existente, setExistente] = useState<{ ventana: VentanaRenovacionDto; mensaje: string } | null>(null);

  if (existente) {
    return <DatosVentana ventana={existente.ventana} nota={existente.mensaje} />;
  }

  async function guardar() {
    if (!apertura || !cierre) {
      setError("Indica la fecha de apertura y la de cierre.");
      return;
    }
    setGuardando(true);
    setError(null);
    const cuerpo: DefinirVentanaRenovacionCuerpo = { programaId, codigoPeriodo, apertura, cierre };
    const resultado = await ejecutarOperacion<VentanaRenovacionDto>("/api/v1/becas/renovaciones/ventanas", {
      cuerpo,
      mensajeGenerico: "No se pudo guardar la ventana de renovación.",
    });
    setGuardando(false);
    if (resultado.ok) {
      router.refresh();
      return;
    }
    // HU-26.1 FA-2 / E10: el programa ya tiene ventana para ese periodo; se muestra la existente.
    if (resultado.problema.ventanaExistente) {
      setExistente({ ventana: resultado.problema.ventanaExistente, mensaje: resultado.problema.mensaje });
      return;
    }
    setError(resultado.problema.mensaje);
  }

  return (
    <SeccionPanel titulo={`Ventana para ${codigoPeriodo}`}>
      <div className="flex flex-col gap-4 pt-4">
        <p className="text-cuerpo text-[var(--color-text-secondary)]">
          Este programa aún no tiene una ventana de renovación para {codigoPeriodo}. El día de cierre se incluye hasta las
          23:59.
        </p>
        <div className="flex flex-col gap-4 md:flex-row">
          <CampoFecha etiqueta="Apertura" value={apertura} onChange={(e) => setApertura(e.target.value)} disabled={guardando} />
          <CampoFecha etiqueta="Cierre" value={cierre} onChange={(e) => setCierre(e.target.value)} disabled={guardando} />
        </div>
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        <div>
          <Boton variante="primario" cargando={guardando} onClick={guardar}>
            Guardar ventana
          </Boton>
        </div>
      </div>
    </SeccionPanel>
  );
}

/**
 * Becas sin solicitud de la ventana (HU-26.2 pasos 6 a 8): la excepción es un formulario, así que se registra en el
 * `PanelLateral` (decisión de Sebas, 20-dic-2026) con su justificación, solo sobre las becas *Activa* sin excepción
 * (design §7).
 */
export function BecasSinSolicitudVista({ datos }: { datos: BecasSinSolicitudDto }) {
  const router = useRouter();
  const vista = vistaBecasSinSolicitud(datos);
  const [seleccionada, setSeleccionada] = useState<FilaBecaSinSolicitud | null>(null);
  const [justificacion, setJustificacion] = useState("");
  const [operationId, setOperationId] = useState(nuevoId);
  const [registrando, setRegistrando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function abrir(fila: FilaBecaSinSolicitud) {
    setSeleccionada(fila);
    setJustificacion("");
    setError(null);
  }

  async function registrar() {
    if (!seleccionada) {
      return;
    }
    setRegistrando(true);
    setError(null);
    const resultado = await ejecutarOperacion<ExcepcionRenovacionDto>(rutaExcepcion(seleccionada.id), {
      cuerpo: cuerpoExcepcion(datos.codigoPeriodo, justificacion, operationId),
      mensajeGenerico: "No se pudo registrar la excepción.",
    });
    setOperationId(siguienteOperacionId(operationId, resultado, nuevoId));
    setRegistrando(false);
    if (resultado.ok) {
      setSeleccionada(null);
      router.refresh();
      return;
    }
    setError(resultado.problema.mensaje);
    if (resultado.problema.status === 409) {
      router.refresh();
    }
  }

  return (
    <SeccionPanel titulo="Becas sin solicitud">
      {vista.nota ? <p className="pt-4 text-cuerpo text-[var(--color-text-secondary)]">{vista.nota}</p> : null}
      <TablaResponsive
        titulo="Becas sin solicitud de renovación"
        filas={vista.filas}
        claveFila={(f) => f.id}
        vacio={vista.vacio}
        columnas={[
          { id: "becario", encabezado: "Becario", principal: true, celda: (f) => f.becario },
          { id: "estado", encabezado: "Estado", anchoRem: 9, celda: (f) => <Estado {...f.estado} /> },
          { id: "excepcion", encabezado: "Excepción", anchoRem: 10, celda: (f) => f.excepcion },
        ]}
        acciones={(f) =>
          f.admiteExcepcion ? (
            <Boton variante="terciario" onClick={() => abrir(f)}>
              Registrar excepción
            </Boton>
          ) : null
        }
      />
      <PanelLateral
        abierto={seleccionada !== null}
        onCerrar={() => setSeleccionada(null)}
        titulo="Registrar excepción"
        bloquearCierre={registrando}
        pie={
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="secundario" anchoCompleto onClick={() => setSeleccionada(null)} disabled={registrando}>
              Cancelar
            </Boton>
            <Boton variante="primario" anchoCompleto cargando={registrando} onClick={registrar}>
              Registrar excepción
            </Boton>
          </div>
        }
      >
        {seleccionada ? (
          <p className="text-cuerpo text-[var(--color-text-secondary)]">
            Beca de {seleccionada.becario}, renovación para {datos.codigoPeriodo}.
          </p>
        ) : null}
        <CampoArea
          etiqueta="Justificación"
          value={justificacion}
          onChange={(e) => setJustificacion(e.target.value)}
          disabled={registrando}
        />
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </PanelLateral>
    </SeccionPanel>
  );
}
