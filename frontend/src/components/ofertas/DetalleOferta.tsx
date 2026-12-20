"use client";

import Link from "next/link";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { ArrowLeft, CheckCircle2 } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { ModalRechazarOferta } from "@/components/ofertas/ModalRechazarOferta";
import { Aviso } from "@/components/ui/Aviso";
import { AvisoFranja } from "@/components/ui/AvisoFranja";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";
import { formatearMoneda } from "@/lib/formato";
import {
  esTitularDeOferta,
  mensajeDeError,
  operationIdAceptacion,
  opcionesRespuesta,
  resumenFranjaOferta,
  siguientePasoTrasAceptar,
  textoQueSigue,
  tonoFranjaOferta,
  type SiguientePaso,
} from "@/lib/ofertas/respuesta";
import { fechaNumerica, situacionOferta } from "@/lib/ofertas/situacion";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { DetalleOfertaDto, OfertaAceptadaRespuesta } from "@/lib/contratos/s4-ofertas";

const CLASE_ENLACE_PRIMARIO =
  "ascenso-focus inline-flex h-11 items-center justify-center gap-2 rounded-[var(--radius-md)] bg-[var(--color-bg-brand)] px-4 text-cuerpo font-semibold text-[var(--color-text-on-brand)] hover:bg-[var(--color-bg-brand-hover)]";

function almacenSesion() {
  try {
    return typeof window === "undefined" ? null : window.sessionStorage;
  } catch {
    return null;
  }
}

/**
 * Detalle de la oferta (molde Figma 05, nodo 16:108): franja turquesa mientras está pendiente con «Aceptar» (único
 * primario) y «Rechazar» sobre color; cuerpo con la oferta, sus condiciones y el panel «Qué sigue». Tras aceptar, la
 * franja pasa a verde y el aviso a todo el ancho lleva el siguiente paso (HU-16.1). La coordinación la ve sin opciones.
 */
export function DetalleOferta({
  oferta,
  usuario,
  periodoActual,
}: {
  oferta: DetalleOfertaDto;
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
}) {
  const router = useRouter();
  const [aceptando, setAceptando] = useState(false);
  const [rechazando, setRechazando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [siguiente, setSiguiente] = useState<SiguientePaso | null>(null);

  const esTitular = esTitularDeOferta(oferta, usuario.usuarioId, usuario.roles);
  const opciones = siguiente ? { aceptar: false, rechazar: false } : opcionesRespuesta(oferta, usuario.usuarioId, usuario.roles);
  const estado = siguiente ? "Aceptada" : oferta.estado;
  const situacion = situacionOferta(estado, oferta.fechaLimite);
  const programa = oferta.nombrePrograma ?? "Programa sin nombre registrado";

  async function aceptar() {
    setAceptando(true);
    setError(null);
    try {
      const operationId = operationIdAceptacion(oferta.ofertaId, almacenSesion(), () => crypto.randomUUID());
      const respuesta = await llamarApiBff<OfertaAceptadaRespuesta>(
        `/api/v1/ofertas/${encodeURIComponent(oferta.ofertaId)}/aceptar`,
        { method: "POST", body: { operationId } }
      );
      setSiguiente(siguientePasoTrasAceptar(respuesta));
    } catch (e) {
      // 409/422 (ya aceptada, doble beneficio, vencida, ya no disponible): el motivo tal cual y el detalle recargado.
      setError(mensajeDeError(e));
      router.refresh();
    } finally {
      setAceptando(false);
    }
  }

  return (
    <FranjaEstado
      tono={siguiente?.tono ?? tonoFranjaOferta(oferta.estado)}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo={`${programa} ${oferta.codigoPeriodo}`}
      estadoBadge={<Estado texto={situacion.texto} tono={situacion.tono} />}
      subtitulo={siguiente ? undefined : (resumenFranjaOferta(oferta, esTitular) ?? undefined)}
      acciones={
        opciones.aceptar || opciones.rechazar ? (
          <>
            {opciones.rechazar ? (
              <Boton variante="secundarioSobreColor" onClick={() => setRechazando(true)} disabled={aceptando}>
                Rechazar
              </Boton>
            ) : null}
            {opciones.aceptar ? (
              <Boton variante="primarioSobreColor" onClick={aceptar} cargando={aceptando}>
                Aceptar
              </Boton>
            ) : null}
          </>
        ) : undefined
      }
      aviso={
        siguiente ? (
          <AvisoFranja
            icono={<CheckCircle2 className="size-5" />}
            texto={siguiente.texto}
            accion={
              <Link href={siguiente.enlace.href} className={CLASE_ENLACE_PRIMARIO}>
                {siguiente.enlace.etiqueta}
              </Link>
            }
          />
        ) : undefined
      }
    >
      <div className="flex flex-col gap-8">
        <Link
          href="/ofertas"
          className="ascenso-focus inline-flex w-fit items-center gap-2 text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
        >
          <ArrowLeft className="size-4" aria-hidden="true" />
          {esTitular ? "Mis ofertas" : "Volver a ofertas"}
        </Link>

        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        {!siguiente && oferta.estado.toUpperCase() === "EXPIRADA" && oferta.mensajeEstado ? (
          <Aviso tono="alerta">{oferta.mensajeEstado}</Aviso>
        ) : null}

        <div className="grid gap-12 lg:grid-cols-[minmax(0,1fr)_20rem]">
          <div className="flex flex-col gap-12">
            <SeccionPanel titulo={esTitular ? "Tu oferta" : "La oferta"}>
              <FilaDato conBorde etiqueta="Monto por periodo" valor={formatearMoneda(oferta.montoPorPeriodo, oferta.moneda)} />
              <FilaDato
                conBorde
                etiqueta="Duración"
                valor={`${oferta.duracionPeriodos} ${oferta.duracionPeriodos === 1 ? "periodo" : "periodos"}`}
              />
              <FilaDato conBorde etiqueta="Monto total" valor={formatearMoneda(oferta.montoTotal, oferta.moneda)} />
              <FilaDato conBorde etiqueta="Exige compromiso" valor={oferta.exigeCompromiso ? "Sí" : "No"} />
              <FilaDato conBorde etiqueta="Fecha límite" valor={`${fechaNumerica(oferta.fechaLimite)}, 23:59`} />
              {/* H8: sin enlace firmado hasta que exista el adaptador real de Firebase (ADR-06). */}
              <FilaDato etiqueta="Carta de otorgamiento" valor={oferta.cartaReferencia ? "Guardada" : "Sin carta"} />
            </SeccionPanel>

            <SeccionPanel titulo="Condiciones de permanencia">
              <FilaDato conBorde etiqueta="Promedio mínimo" valor={String(oferta.condiciones.promedioMinimo)} />
              <FilaDato
                conBorde
                etiqueta="Horas de servicio"
                valor={oferta.condiciones.horasServicio > 0 ? `${oferta.condiciones.horasServicio} horas` : "No exige"}
              />
              <FilaDato etiqueta="Reportes exigidos" valor={oferta.condiciones.reportesExigidos || "—"} />
            </SeccionPanel>
          </div>

          <SeccionPanel titulo="Qué sigue">
            <p className="py-4 text-cuerpo text-[var(--color-text-secondary)]">
              {siguiente ? siguiente.texto : textoQueSigue(oferta, esTitular)}
            </p>
            {!siguiente && esTitular && oferta.estado.toUpperCase() === "ACEPTADA" ? (
              <Link
                href="/becas"
                className="ascenso-focus text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
              >
                Ver mis becas
              </Link>
            ) : null}
          </SeccionPanel>
        </div>
      </div>

      <ModalRechazarOferta
        ofertaId={oferta.ofertaId}
        abierto={rechazando}
        onCerrar={() => setRechazando(false)}
        onRechazada={() => {
          setRechazando(false);
          router.refresh();
        }}
      />
    </FranjaEstado>
  );
}
