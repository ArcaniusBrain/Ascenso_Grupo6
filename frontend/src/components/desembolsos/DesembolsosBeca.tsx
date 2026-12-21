"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { DetalleDesembolso } from "@/components/desembolsos/DetalleDesembolso";
import { EditorCalendario } from "@/components/desembolsos/EditorCalendario";
import { PanelAccionDesembolso, type AccionPanel } from "@/components/desembolsos/PanelAccionDesembolso";
import { llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import {
  desembolsosDelPeriodo,
  periodoInicial,
  periodosDelCalendario,
  tramoDelPeriodo,
  vistaEditorCalendario,
} from "@/lib/desembolsos/calendario";
import {
  ETIQUETA_ACCION,
  accionDeFila,
  desdeCalendario,
  etiquetaModalidad,
  presentacionEstado,
  puedeMarcarIncidencia,
  type DesembolsoVista,
} from "@/lib/desembolsos/estados";
import { formatearFechaCorta, formatearMoneda } from "@/lib/formato";
import type { CalendarioDesembolsosDto } from "@/lib/contratos/s4-desembolsos";

/**
 * Pestaña «Desembolsos» de la beca (HU-19.1, HU-20.1, HU-20.2; D4 y D5): lista del periodo con fecha, monto,
 * destinatario y estado, y el detalle de cada desembolso. Finanzas además edita el calendario (si el sistema lo
 * permite; si no, ve el motivo tal cual) y registra, confirma, marca o resuelve desde cada desembolso. El becario y el
 * coordinador solo consultan.
 */
export function DesembolsosBeca({
  calendarioInicial,
  becarioNombre,
  programaNombre,
  esFinanzas,
  esTitular,
  periodoActual,
}: {
  calendarioInicial: CalendarioDesembolsosDto;
  becarioNombre: string;
  programaNombre: string | null;
  esFinanzas: boolean;
  esTitular: boolean;
  periodoActual: string | null;
}) {
  const router = useRouter();
  const [calendario, setCalendario] = useState(calendarioInicial);
  const [periodo, setPeriodo] = useState<string | null>(() => periodoInicial(calendarioInicial, periodoActual));
  const [abierto, setAbierto] = useState<string | null>(null);
  const [accion, setAccion] = useState<{ tipo: AccionPanel; desembolso: DesembolsoVista } | null>(null);
  const [errorRecarga, setErrorRecarga] = useState<string | null>(null);
  // Tras una acción sobre un pago cambia la versión de la beca: el editor se vuelve a abrir con la vigente.
  const [aperturaEditor, setAperturaEditor] = useState(0);

  const periodos = periodosDelCalendario(calendario);
  const tramo = periodo ? tramoDelPeriodo(calendario, periodo) : null;
  const filas = periodo
    ? desembolsosDelPeriodo(calendario, periodo).map((d) => desdeCalendario(d, calendario.becaId, becarioNombre, programaNombre))
    : [];

  async function recargar() {
    try {
      setCalendario(
        await llamarApiBff<CalendarioDesembolsosDto>(`/api/v1/becas/${encodeURIComponent(calendario.becaId)}/calendario-desembolsos`)
      );
      setErrorRecarga(null);
      setAperturaEditor((n) => n + 1);
      // La franja (escalera y montos recibidos) se pinta en el servidor.
      router.refresh();
    } catch (e) {
      setErrorRecarga(mensajeDeError(e));
    }
  }

  return (
    <SeccionPanel titulo={esTitular ? "Tus desembolsos" : "Desembolsos"}>
      <div className="flex flex-col gap-6 pt-4">
        {periodos.length > 1 ? (
          <nav aria-label="Periodos" className="flex flex-wrap gap-2">
            {periodos.map((p) => (
              <Boton
                key={p}
                variante={p === periodo ? "secundario" : "terciario"}
                aria-pressed={p === periodo}
                onClick={() => {
                  setPeriodo(p);
                  setAbierto(null);
                }}
              >
                {p}
              </Boton>
            ))}
          </nav>
        ) : null}

        {tramo ? (
          <div>
            <FilaDato conBorde etiqueta="Modalidad" valor={etiquetaModalidad(calendario.modalidad)} />
            {calendario.montoPorPeriodoPrograma !== null ? (
              <FilaDato conBorde etiqueta="Monto del periodo del programa" valor={formatearMoneda(calendario.montoPorPeriodoPrograma, tramo.moneda)} />
            ) : null}
            <FilaDato
              etiqueta={`Programado en ${tramo.codigoPeriodo}`}
              valor={`${formatearMoneda(tramo.totalProgramado, tramo.moneda)} de ${formatearMoneda(tramo.montoAprobado, tramo.moneda)} aprobados`}
            />
          </div>
        ) : null}

        <TablaResponsive<DesembolsoVista>
          titulo={`Desembolsos ${periodo ?? ""}`}
          filas={filas}
          claveFila={(d) => d.id}
          vacio="Todavía no hay desembolsos programados."
          columnas={[
            { id: "fecha", encabezado: "Fecha prevista", principal: true, celda: (d) => formatearFechaCorta(d.fechaPrevista) },
            { id: "monto", encabezado: "Monto", anchoRem: 7, alineacion: "fin", celda: (d) => formatearMoneda(d.monto, d.moneda) },
            { id: "destinatario", encabezado: "Destinatario", anchoRem: 11, celda: (d) => d.destinatarioNombre },
            {
              id: "estado",
              encabezado: "Estado",
              anchoRem: 11,
              celda: (d) => {
                const e = presentacionEstado(d);
                return <Estado texto={e.texto} tono={e.tono} />;
              },
            },
          ]}
          acciones={(d) => {
            const principal = esFinanzas ? accionDeFila(d) : "detalle";
            return principal === "detalle" ? (
              <Boton variante="terciario" aria-expanded={abierto === d.id} onClick={() => setAbierto(abierto === d.id ? null : d.id)}>
                {abierto === d.id ? "Ocultar detalle" : "Ver detalle"}
              </Boton>
            ) : (
              <div className="flex flex-wrap justify-end gap-2">
                <Boton variante="secundario" onClick={() => setAccion({ tipo: principal, desembolso: d })}>
                  {ETIQUETA_ACCION[principal]}
                </Boton>
                <Boton variante="terciario" aria-expanded={abierto === d.id} onClick={() => setAbierto(abierto === d.id ? null : d.id)}>
                  Detalle
                </Boton>
              </div>
            );
          }}
        />

        {filas
          .filter((d) => d.id === abierto)
          .map((d) => (
            <DetalleDesembolso
              key={d.id}
              desembolso={d}
              mostrarPersonal={!esTitular}
              acciones={
                esFinanzas && puedeMarcarIncidencia(d) ? (
                  <Boton variante="secundario" onClick={() => setAccion({ tipo: "marcar", desembolso: d })}>
                    Marcar como fallido o devuelto
                  </Boton>
                ) : undefined
              }
            />
          ))}

        {errorRecarga ? <Aviso tono="peligro">{errorRecarga}</Aviso> : null}

        {(() => {
          const vista = vistaEditorCalendario(calendario, esFinanzas, Boolean(periodo));
          if (vista.tipo === "editor" && periodo) {
            return (
              <EditorCalendario
                key={`${periodo}-${aperturaEditor}`}
                calendario={calendario}
                periodo={periodo}
                tramo={tramo}
                onCalendario={setCalendario}
              />
            );
          }
          return vista.tipo === "motivo" ? (
            <Aviso tono="info" titulo="No se puede definir el calendario">
              {vista.motivo}
            </Aviso>
          ) : null;
        })()}
      </div>

      <PanelAccionDesembolso
        accion={accion?.tipo ?? null}
        desembolso={accion?.desembolso ?? null}
        onCerrar={() => setAccion(null)}
        onTerminado={recargar}
      />
    </SeccionPanel>
  );
}
