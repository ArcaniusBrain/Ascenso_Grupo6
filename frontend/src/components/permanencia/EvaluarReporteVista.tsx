"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { ArrowLeft } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { ErrorApiAscenso, llamarApiBff } from "@/lib/bff/client";
import type { EvaluacionCumplimientoDto, ReporteParaEvaluarDto } from "@/lib/contratos/s5-permanencia";
import { formatearFechaCorta } from "@/lib/formato";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import { etiquetaVia } from "@/lib/permanencia/etiquetas";
import { cuerpoEvaluacion, reaccionErrorEvaluacion, resumenEvaluacion, type Marcas } from "@/lib/permanencia/evaluacion";

function claseOpcion(marcada: boolean): string {
  return `flex flex-1 cursor-pointer items-center gap-2 rounded-[var(--radius-md)] px-4 py-3 text-cuerpo ${
    marcada ? "border-2 border-[var(--color-border-brand)]" : "border border-[var(--color-border-strong)]"
  }`;
}

/**
 * Evaluar un reporte académico (RF-25 · HU-25.1 pasos 5 a 8; design §2): el reporte, las condiciones vigentes del
 * programa con «Cumple» o «No cumple» sin marca previa y el único primario «Registrar evaluación». Si ya está evaluado,
 * la evaluación válida en solo lectura.
 */
export function EvaluarReporteVista({
  reporteId,
  datos,
  becario,
  programa,
}: {
  reporteId: string;
  datos: ReporteParaEvaluarDto;
  becario: string;
  programa: string;
}) {
  const router = useRouter();
  const [marcas, setMarcas] = useState<Marcas>({});
  const [registrada, setRegistrada] = useState<EvaluacionCumplimientoDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  const evaluacion = registrada ?? datos.evaluacion ?? null;
  const { reporte } = datos;

  async function registrar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setEnviando(true);
    setError(null);
    try {
      const resultado = await llamarApiBff<EvaluacionCumplimientoDto>(
        `/api/v1/reportes-academicos/${encodeURIComponent(reporteId)}/evaluacion-cumplimiento`,
        { method: "POST", body: cuerpoEvaluacion(datos.condiciones, marcas) }
      );
      setRegistrada(resultado);
      router.refresh();
    } catch (err) {
      const reaccion =
        err instanceof ErrorApiAscenso
          ? reaccionErrorEvaluacion({ status: err.status, code: err.code, message: err.message })
          : { mensaje: mensajeDeError(err), recargar: false };
      setError(reaccion.mensaje);
      if (reaccion.recargar) {
        // E8 o condiciones desactualizadas: la página vuelve a pedir el reporte y pinta el estado vigente.
        router.refresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  const resumen = evaluacion ? resumenEvaluacion(evaluacion) : null;

  return (
    <div className="flex flex-col gap-10">
      <Link
        href="/permanencia"
        className="ascenso-focus inline-flex w-fit items-center gap-2 rounded-[var(--radius-sm)] text-cuerpo font-semibold text-[var(--color-text-brand)] hover:underline"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        <span>Volver a Permanencia</span>
      </Link>

      <div className="grid grid-cols-1 gap-12 lg:grid-cols-[1fr_22.5rem] lg:gap-16">
        <div className="flex flex-col gap-6">
          {resumen ? (
            <SeccionPanel
              titulo="Evaluación registrada"
              accion={<Estado texto={resumen.resultado} tono={resumen.tono} />}
            >
              {error ? (
                <Aviso tono="alerta" className="mt-4">
                  {error}
                </Aviso>
              ) : null}
              <div className="flex flex-col">
                {resumen.filas.map((f) => (
                  <FilaDato key={f.condicion} conBorde etiqueta={f.condicion} valor={<Estado texto={f.texto} tono={f.tono} />} />
                ))}
                <FilaDato etiqueta="Evaluada el" valor={resumen.fecha} />
              </div>
              {resumen.avisoPendiente ? (
                <Aviso tono="alerta" className="mt-4">
                  {resumen.avisoPendiente}{" "}
                  <Link href="/permanencia" className="ascenso-focus font-semibold underline">
                    Ir a Consecuencias por aplicar
                  </Link>
                </Aviso>
              ) : null}
            </SeccionPanel>
          ) : datos.condiciones.length === 0 ? (
            <SeccionPanel titulo="Condiciones de permanencia">
              <Aviso tono="info" className="mt-4">
                {datos.mensajeSinCondiciones ?? "Este programa no tiene condiciones de permanencia definidas."}
              </Aviso>
            </SeccionPanel>
          ) : (
            <SeccionPanel titulo="Condiciones de permanencia">
              <form onSubmit={registrar} className="flex flex-col gap-6 pt-4">
                <p className="text-cuerpo text-[var(--color-text-secondary)]">
                  Indica si el becario cumple cada condición con los datos de su reporte.
                </p>
                {datos.condiciones.map((condicion, i) => (
                  <fieldset key={condicion} className="flex flex-col gap-3 border-b border-[var(--color-border-default)] pb-6 last:border-b-0">
                    <legend className="pb-3 text-cuerpo font-semibold text-[var(--color-text-primary)]">{condicion}</legend>
                    <div className="flex flex-col gap-3 sm:flex-row">
                      {[
                        { valor: true, etiqueta: "Cumple" },
                        { valor: false, etiqueta: "No cumple" },
                      ].map((op) => (
                        <label key={op.etiqueta} className={claseOpcion(marcas[condicion] === op.valor)}>
                          <input
                            type="radio"
                            name={`condicion-${i}`}
                            checked={marcas[condicion] === op.valor}
                            onChange={() => setMarcas((m) => ({ ...m, [condicion]: op.valor }))}
                          />
                          {op.etiqueta}
                        </label>
                      ))}
                    </div>
                  </fieldset>
                ))}
                {error ? <Aviso tono="peligro">{error}</Aviso> : null}
                <div>
                  <Boton type="submit" cargando={enviando}>
                    Registrar evaluación
                  </Boton>
                </div>
                <p className="text-pequeno text-[var(--color-text-muted)]">
                  La evaluación queda en el registro de decisiones con tu usuario, la fecha y la hora.
                </p>
              </form>
            </SeccionPanel>
          )}
        </div>

        <aside>
          <SeccionPanel titulo="Reporte académico">
            <FilaDato conBorde etiqueta="Becario" valor={becario} />
            <FilaDato conBorde etiqueta="Programa" valor={programa} />
            <FilaDato conBorde etiqueta="Periodo" valor={reporte.codigoPeriodo} />
            <FilaDato conBorde etiqueta="Promedio" valor={reporte.promedio.toLocaleString("es-VE")} />
            <FilaDato conBorde etiqueta="Materias aprobadas" valor={String(reporte.materiasAprobadas)} />
            <FilaDato conBorde etiqueta="Materias reprobadas" valor={String(reporte.materiasReprobadas)} />
            <FilaDato conBorde etiqueta="Matrícula" valor={reporte.estadoMatricula} />
            <FilaDato conBorde etiqueta="Vía" valor={etiquetaVia(reporte.origen)} />
            {reporte.origen !== "BECARIO" && reporte.origenDescripcion && reporte.origenDescripcion !== reporte.origen ? (
              <FilaDato conBorde etiqueta="Universidad" valor={reporte.origenDescripcion} />
            ) : null}
            <FilaDato
              etiqueta="Entregado"
              valor={
                <span className="inline-flex flex-wrap items-center justify-end gap-2">
                  <span>{formatearFechaCorta(reporte.entregadoUtc)}</span>
                  {reporte.tardio ? <Estado texto="Entrega tardía" tono="alerta" /> : null}
                </span>
              }
            />
          </SeccionPanel>
        </aside>
      </div>
    </div>
  );
}
