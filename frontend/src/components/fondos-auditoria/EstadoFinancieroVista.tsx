"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { FileSpreadsheet, ShieldAlert } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { SelectorPrograma } from "@/components/becas/SelectorPrograma";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { EcuacionFondos } from "@/components/fondos-auditoria/EcuacionFondos";
import { ExportacionesSesion } from "@/components/fondos-auditoria/ExportacionesSesion";
import { useExportacionesSesion } from "@/components/fondos-auditoria/useExportacionesSesion";
import { llamarApiBff } from "@/lib/bff/client";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { FormatoExportacion } from "@/lib/contratos/s6-fondos-auditoria";
import {
  construirSolicitudExportacion,
  filasBecasPorEstado,
  filasComprometido,
  MENSAJE_SIN_PROGRAMA,
  NOTA_SIN_MOVIMIENTOS,
  puedeExportar,
  rutaExportacionesFinancieras,
  terminosEcuacion,
  type ResultadoEstadoFinanciero,
} from "@/lib/fondos-auditoria/estadoFinanciero";
import { OPCIONES_FORMATO, type ErrorExportacion } from "@/lib/fondos-auditoria/exportaciones";
import { formatearFechaHoraNegocio } from "@/lib/fondos-auditoria/formato";

const MENSAJE_ERROR_EXPORTAR = "No se pudo solicitar la exportación del estado financiero.";

/**
 * Estado financiero de un programa para Finanzas y Dirección (RF-23 · HU-23.1). Las cifras llegan del servidor
 * (`?programa=`); aquí solo se exporta la misma instantánea mostrada y se siguen las exportaciones de la sesión.
 * Un solo botón primario: «Exportar».
 */
export function EstadoFinancieroVista({
  usuario,
  periodoActual,
  programas,
  programaId,
  resultado,
  errorProgramas,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  programas: { id: string; nombre: string }[];
  programaId: string | null;
  resultado: ResultadoEstadoFinanciero;
  errorProgramas: string | null;
}) {
  const router = useRouter();
  const [formato, setFormato] = useState<FormatoExportacion>("CSV");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<ErrorExportacion | null>(null);
  const { filas, exportar, descargar, descargando } = useExportacionesSesion("financiero", usuario.usuarioId);

  const estado = resultado.tipo === "cifras" ? resultado.estado : null;
  const nombrePrograma = programas.find((p) => p.id === programaId)?.nombre ?? null;
  const filasDelPrograma = filas.filter((f) => f.entrada.programaId === programaId);

  async function exportarEstado(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const solicitud = construirSolicitudExportacion(estado, formato);
    if (!solicitud || !programaId) {
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      setError(
        await exportar(
          () => llamarApiBff(rutaExportacionesFinancieras(programaId), { method: "POST", body: solicitud }),
          MENSAJE_ERROR_EXPORTAR
        )
      );
    } finally {
      setEnviando(false);
    }
  }

  async function descargarArchivo(vista: Parameters<typeof descargar>[0]) {
    setError(await descargar(vista));
  }

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Estado financiero"
      subtitulo={
        nombrePrograma
          ? `${nombrePrograma}: presupuesto, comprometido, desembolsado y disponible.`
          : "Presupuesto, comprometido, desembolsado y disponible de cada programa."
      }
      cifras={
        estado ? (
          <EcuacionFondos
            terminos={terminosEcuacion(estado)}
            nota={`Cifras calculadas el ${formatearFechaHoraNegocio(estado.calculadoEnUtc)}${
              estado.sinMovimientos ? `. ${NOTA_SIN_MOVIMIENTOS}` : ""
            }`}
          />
        ) : undefined
      }
    >
      <div className="flex flex-col gap-8">
        {errorProgramas ? <Aviso tono="alerta">{errorProgramas}</Aviso> : null}

        <div className="max-w-sm">
          <SelectorPrograma programas={programas} seleccionado={programaId} />
        </div>

        {resultado.tipo === "sinPrograma" ? (
          <p className="text-cuerpo text-[var(--color-text-secondary)]">{MENSAJE_SIN_PROGRAMA}</p>
        ) : null}

        {resultado.tipo === "accesoDenegado" ? (
          <Aviso tono="peligro" titulo="Acceso denegado">
            <span className="inline-flex items-center gap-2">
              <ShieldAlert className="size-4 shrink-0" aria-hidden="true" />
              {resultado.mensaje}
            </span>
          </Aviso>
        ) : null}

        {resultado.tipo === "error" ? <Aviso tono="alerta">{resultado.mensaje}</Aviso> : null}

        {estado ? (
          <div className="grid grid-cols-1 gap-8 lg:grid-cols-2">
            <SeccionPanel titulo="Comprometido">
              {filasComprometido(estado).map((f, i, todas) => (
                <FilaDato key={f.id} etiqueta={f.etiqueta} valor={f.valor} conBorde={i < todas.length - 1} />
              ))}
            </SeccionPanel>
            <SeccionPanel titulo="Becas por estado">
              {filasBecasPorEstado(estado).map((f, i, todas) => (
                <FilaDato key={f.id} etiqueta={f.etiqueta} valor={f.valor} conBorde={i < todas.length - 1} />
              ))}
            </SeccionPanel>
          </div>
        ) : null}

        {puedeExportar(resultado) ? (
          <SeccionPanel titulo="Exportar">
            <div className="flex flex-col gap-6 py-4">
              <form onSubmit={exportarEstado} className="grid grid-cols-1 items-end gap-4 sm:grid-cols-[minmax(0,20rem)_auto]">
                <CampoSelect
                  etiqueta="Formato"
                  opciones={OPCIONES_FORMATO}
                  value={formato}
                  onChange={(ev) => setFormato(ev.target.value as FormatoExportacion)}
                  ayuda="El archivo lleva las mismas cifras que ves en pantalla."
                />
                <Boton
                  type="submit"
                  variante="primario"
                  cargando={enviando}
                  icono={<FileSpreadsheet className="size-4" aria-hidden="true" />}
                >
                  Exportar
                </Boton>
              </form>

              {error ? (
                <Aviso tono={error.accesoDenegado ? "peligro" : "alerta"} titulo={error.accesoDenegado ? "Acceso denegado" : undefined}>
                  <span className="flex flex-col items-start gap-2">
                    <span>{error.mensaje}</span>
                    {error.codigo === "SNAPSHOT_NO_ENCONTRADO" ? (
                      <Boton variante="terciario" onClick={() => router.refresh()}>
                        Volver a consultar las cifras
                      </Boton>
                    ) : null}
                  </span>
                </Aviso>
              ) : null}

              <ExportacionesSesion
                filas={filasDelPrograma}
                vacio="Todavía no exportaste este programa en esta sesión."
                descargando={descargando}
                onDescargar={descargarArchivo}
              />
            </div>
          </SeccionPanel>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
