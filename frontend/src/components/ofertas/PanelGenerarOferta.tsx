"use client";

import { useId, useRef, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";
import { formatearMoneda } from "@/lib/formato";
import {
  NOTA_FECHA_LIMITE,
  cuerpoEmision,
  hoyEnNegocio,
  montoTotalPrograma,
  operationIdDelIntento,
  validarFechaLimite,
} from "@/lib/ofertas/emision";
import { mensajeDeError } from "@/lib/ofertas/respuesta";
import { nombreCandidata } from "@/lib/ofertas/situacion";
import type { ProgramaDetalleDto } from "@/lib/contratos/s2";
import type { OfertaEmitidaRespuesta, PostulacionCandidataDto } from "@/lib/contratos/s4-ofertas";

/**
 * «Generar oferta» (HU-15.1 flujo pasos 2 y 3, Escenarios 1 a 4, 11 y 12; Figma 12, nodo 78:812): panel lateral con la
 * revisión previa del monto fijo por periodo, la duración, las condiciones y la fecha límite; sin código de un solo uso.
 * Un error del sistema deja el panel abierto con los datos y el mismo `operationId` para reintentar.
 */
export function PanelGenerarOferta({
  candidata,
  programa,
  errorPrograma,
  onCerrar,
}: {
  candidata: PostulacionCandidataDto | null;
  programa: ProgramaDetalleDto | null;
  errorPrograma: string | null;
  onCerrar: () => void;
}) {
  const router = useRouter();
  const formularioId = useId();
  const operationId = useRef<string | null>(null);
  const [fecha, setFecha] = useState("");
  const [errorFecha, setErrorFecha] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function generar(e: FormEvent) {
    e.preventDefault();
    if (!candidata) {
      return;
    }
    const invalida = validarFechaLimite(fecha, new Date());
    setErrorFecha(invalida);
    if (invalida) {
      return;
    }
    operationId.current = operationIdDelIntento(operationId.current, () => crypto.randomUUID());
    setEnviando(true);
    setError(null);
    try {
      await llamarApiBff<OfertaEmitidaRespuesta>("/api/v1/ofertas", {
        method: "POST",
        body: cuerpoEmision(candidata.postulacionId, fecha, operationId.current),
      });
      onCerrar();
      router.refresh();
    } catch (err) {
      setError(mensajeDeError(err));
    } finally {
      setEnviando(false);
    }
  }

  const condiciones = programa?.condiciones ?? null;

  return (
    <PanelLateral
      abierto={candidata !== null}
      onCerrar={onCerrar}
      titulo="Generar oferta"
      bloquearCierre={enviando}
      pie={
        <div className="flex flex-col-reverse gap-3 sm:flex-row">
          <Boton variante="secundario" anchoCompleto onClick={onCerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" form={formularioId} anchoCompleto cargando={enviando}>
            Generar oferta
          </Boton>
        </div>
      }
    >
      {candidata ? (
        // Bajo el título, como en Figma 12 (8 px entre título y detalle; el panel separa sus bloques 32 px).
        <p className="-mt-6 text-cuerpo text-[var(--color-text-secondary)]">
          {`${nombreCandidata(candidata)} · periodo ${candidata.codigoPeriodo}`}
        </p>
      ) : null}
      <form id={formularioId} className="flex flex-col gap-8" onSubmit={generar} noValidate>
        {errorPrograma ? <Aviso tono="peligro">{errorPrograma}</Aviso> : null}
        {programa ? (
          <div className="flex flex-col">
            <FilaDato conBorde etiqueta="Programa" valor={programa.nombre} />
            <FilaDato
              conBorde
              etiqueta="Monto fijo por periodo"
              valor={formatearMoneda(programa.montoPorPeriodo, programa.moneda)}
            />
            <FilaDato
              conBorde
              etiqueta="Duración"
              valor={`${programa.duracionPeriodos} ${programa.duracionPeriodos === 1 ? "periodo" : "periodos"}`}
            />
            <FilaDato
              conBorde
              etiqueta="Monto total"
              valor={formatearMoneda(montoTotalPrograma(programa.montoPorPeriodo, programa.duracionPeriodos), programa.moneda)}
            />
            <FilaDato conBorde etiqueta="Exige compromiso" valor={programa.exigeCompromiso ? "Sí" : "No"} />
            {condiciones ? (
              <>
                <FilaDato conBorde etiqueta="Promedio mínimo" valor={String(condiciones.promedioMinimo)} />
                <FilaDato conBorde etiqueta="Horas de servicio" valor={condiciones.leyendaHorasServicio} />
                <FilaDato
                  conBorde
                  etiqueta="Reportes exigidos"
                  valor={condiciones.reportesExigidos.length > 0 ? condiciones.reportesExigidos.join(", ") : "—"}
                />
              </>
            ) : (
              <FilaDato conBorde etiqueta="Condiciones de permanencia" valor="Sin definir" />
            )}
          </div>
        ) : null}

        <CampoFecha
          etiqueta="Fecha límite de aceptación"
          value={fecha}
          min={hoyEnNegocio(new Date())}
          onChange={(e) => setFecha(e.target.value)}
          ayuda={NOTA_FECHA_LIMITE}
          error={errorFecha ?? undefined}
          required
        />

        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </form>
    </PanelLateral>
  );
}
