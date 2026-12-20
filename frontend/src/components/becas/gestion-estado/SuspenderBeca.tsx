"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { Modal } from "@/components/ui/Modal";
import { llamarApiBff } from "@/lib/bff/client";
import type { OperacionConfirmada } from "@/lib/contratos/s4-gestion-estado";
import { mensajeDe, problemaDeError } from "@/lib/gestion-estado-beca/errores";
import {
  FORMULARIO_SUSPENSION_VACIO,
  armarSolicitudSuspension,
  type FormularioSuspension,
} from "@/lib/gestion-estado-beca/suspension";

/**
 * Ventana «Suspender beca» (HU-21.1, design D3): motivo, lo que el becario debe resolver y fecha de revisión o
 * indefinida. Envía tal cual lo escrito; S4 valida y su mensaje se muestra sin cerrar la ventana.
 */
export function SuspenderBeca({ becaId, abierto, onCerrar }: { becaId: string; abierto: boolean; onCerrar: () => void }) {
  const router = useRouter();
  const [formulario, setFormulario] = useState<FormularioSuspension>(FORMULARIO_SUSPENSION_VACIO);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function cerrar() {
    if (enviando) {
      return;
    }
    setFormulario(FORMULARIO_SUSPENSION_VACIO);
    setError(null);
    onCerrar();
  }

  function cambiar(parcial: Partial<FormularioSuspension>) {
    setFormulario((f) => ({ ...f, ...parcial }));
    setError(null);
  }

  async function confirmar(e: FormEvent) {
    e.preventDefault();
    setEnviando(true);
    setError(null);
    try {
      await llamarApiBff<OperacionConfirmada>(`/api/v1/becas/${encodeURIComponent(becaId)}/suspender`, {
        method: "POST",
        body: armarSolicitudSuspension(formulario),
      });
      setFormulario(FORMULARIO_SUSPENSION_VACIO);
      onCerrar();
      router.refresh();
    } catch (err) {
      const problema = problemaDeError(err);
      setError(mensajeDe(problema));
      if (problema.status === 409) {
        router.refresh();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto={abierto} onCerrar={cerrar} titulo="Suspender beca" descripcion="El becario verá el motivo y lo que debe resolver.">
      <form onSubmit={confirmar} className="flex flex-col gap-5" noValidate>
        <CampoArea
          etiqueta="Motivo de la suspensión"
          value={formulario.motivo}
          onChange={(e) => cambiar({ motivo: e.target.value })}
          rows={3}
        />
        <CampoArea
          etiqueta="Lo que el becario debe resolver"
          value={formulario.accionRequerida}
          onChange={(e) => cambiar({ accionRequerida: e.target.value })}
          rows={3}
        />
        <CampoFecha
          etiqueta="Fecha de revisión"
          value={formulario.indefinida ? "" : formulario.fechaRevision}
          disabled={formulario.indefinida}
          onChange={(e) => cambiar({ fechaRevision: e.target.value })}
        />
        <label className="flex cursor-pointer items-start gap-3 text-cuerpo text-[var(--color-text-primary)]">
          <input
            type="checkbox"
            className="ascenso-focus mt-1 size-4 shrink-0"
            checked={formulario.indefinida}
            onChange={(e) => cambiar({ indefinida: e.target.checked, fechaRevision: e.target.checked ? "" : formulario.fechaRevision })}
          />
          <span>Suspensión indefinida (sin fecha de revisión)</span>
        </label>

        {error ? <Aviso tono="peligro">{error}</Aviso> : null}

        <div className="flex flex-col-reverse gap-3 pt-2 sm:flex-row sm:justify-end">
          <Boton variante="secundario" onClick={cerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" cargando={enviando}>
            Confirmar suspensión
          </Boton>
        </div>
      </form>
    </Modal>
  );
}
