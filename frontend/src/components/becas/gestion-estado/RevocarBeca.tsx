"use client";

import { useId, useReducer, useRef, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { ConfirmacionConCodigo, type DatoResumen } from "@/components/ui/ConfirmacionConCodigo";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import type { OperacionConfirmada, RevocacionRequest } from "@/lib/contratos/s4-gestion-estado";
import { mensajeDe, problemaDeError } from "@/lib/gestion-estado-beca/errores";
import {
  ADVERTENCIA_DEFINITIVA,
  ESTADO_INICIAL_REVOCACION,
  interpretarFalloRevocacion,
  panelCodigoAbierto,
  puedeContinuar,
  reducirRevocacion,
} from "@/lib/gestion-estado-beca/revocacion";

export interface DatosBecaRevocacion {
  becario: string;
  programa: string;
  estado: string;
}

/** Antetítulos de los dos pasos del panel (Figma 20 muestra «Paso 2 de 2 · Código»). */
export const PASO_MOTIVO = "Paso 1 de 2 · Motivo";
export const PASO_CODIGO = "Paso 2 de 2 · Código";

/**
 * Revocación en dos pasos (HU-22.1, design D5; Figma 20), los dos en panel lateral: primero el motivo y el
 * incumplimiento grave, que S4 valida sin enviar código; con el visto bueno, «Confirmar con código» con la operación
 * `REVOCAR_BECA`, la advertencia de revocación definitiva repetida junto al código y el botón de peligro.
 * El `operationId` se estrena con cada código y se reutiliza si se reintenta el mismo (R42).
 */
export function RevocarBeca({
  becaId,
  datos,
  abierto,
  onCerrar,
}: {
  becaId: string;
  datos: DatosBecaRevocacion;
  abierto: boolean;
  onCerrar: () => void;
}) {
  const router = useRouter();
  const formId = useId();
  const [estado, despachar] = useReducer(reducirRevocacion, ESTADO_INICIAL_REVOCACION);
  const operacion = useRef<{ challengeId: string; operationId: string } | null>(null);
  const ruta = `/api/v1/becas/${encodeURIComponent(becaId)}`;

  function cerrar() {
    if (estado.fase === "validando" || estado.fase === "confirmando") {
      return;
    }
    operacion.current = null;
    despachar({ tipo: "reiniciar" });
    onCerrar();
  }

  async function continuar(e: FormEvent) {
    e.preventDefault();
    if (!puedeContinuar(estado)) {
      return;
    }
    despachar({ tipo: "validar" });
    try {
      await llamarApiBff<void>(`${ruta}/revocacion/validar`, {
        method: "POST",
        body: { motivo: estado.motivo, incumplimientoGrave: estado.incumplimientoGrave },
      });
      despachar({ tipo: "validada" });
    } catch (err) {
      const problema = problemaDeError(err);
      despachar({ tipo: "validacionFallida", mensaje: mensajeDe(problema) });
      if (problema.status === 409) {
        router.refresh();
      }
    }
  }

  async function confirmar(challengeId: string, codigo: string) {
    const previa = operacion.current;
    const operationId = previa && previa.challengeId === challengeId ? previa.operationId : crypto.randomUUID();
    operacion.current = { challengeId, operationId };
    despachar({ tipo: "confirmar", challengeId, nuevoOperationId: operationId });

    const cuerpo: RevocacionRequest = {
      justificacion: estado.motivo,
      incumplimientoGrave: estado.incumplimientoGrave,
      operationId,
      otp: { challengeId, codigo },
    };
    try {
      await llamarApiBff<OperacionConfirmada>(`${ruta}/revocar`, { method: "POST", body: cuerpo });
      despachar({ tipo: "confirmada" });
    } catch (err) {
      const problema = problemaDeError(err);
      const fallo = interpretarFalloRevocacion(problema);
      if (fallo.descartarCodigo) {
        operacion.current = null;
      }
      despachar({ tipo: "confirmacionFallida", problema });
      if (fallo.fase === "conflicto") {
        router.refresh();
      }
      // El panel muestra el mensaje del sistema tal cual.
      throw new Error(fallo.mensaje);
    }
  }

  const resumen: DatoResumen[] = [
    { etiqueta: "Becario", valor: datos.becario },
    { etiqueta: "Programa", valor: datos.programa },
    { etiqueta: "Estado actual", valor: datos.estado },
    { etiqueta: "Motivo", valor: estado.motivo.trim() },
    { etiqueta: "Incumplimiento grave", valor: estado.incumplimientoGrave ? "Sí" : "No" },
  ];
  const editable = estado.fase === "formulario";

  return (
    <>
      <PanelLateral
        abierto={abierto && !panelCodigoAbierto(estado)}
        onCerrar={cerrar}
        titulo="Revocar beca"
        antetitulo={PASO_MOTIVO}
        bloquearCierre={estado.fase === "validando"}
        pie={
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="secundario" anchoCompleto onClick={cerrar} disabled={estado.fase === "validando"}>
              {editable || estado.fase === "validando" ? "Cancelar" : "Cerrar"}
            </Boton>
            <Boton
              type="submit"
              form={formId}
              anchoCompleto
              disabled={!editable && estado.fase !== "validando"}
              cargando={estado.fase === "validando"}
            >
              Continuar
            </Boton>
          </div>
        }
      >
        <form id={formId} onSubmit={continuar} className="flex flex-col gap-5" noValidate>
          <CampoArea
            etiqueta="Motivo de la revocación"
            value={estado.motivo}
            disabled={!editable}
            onChange={(e) => despachar({ tipo: "editar", motivo: e.target.value })}
            rows={3}
          />
          <label className="flex cursor-pointer items-start gap-3 text-cuerpo text-[var(--color-text-primary)]">
            <input
              type="checkbox"
              className="ascenso-focus mt-1 size-4 shrink-0"
              checked={estado.incumplimientoGrave}
              disabled={!editable}
              onChange={(e) => despachar({ tipo: "editar", incumplimientoGrave: e.target.checked })}
            />
            <span>La revocación se debe a un incumplimiento grave</span>
          </label>

          <Aviso tono="alerta">{ADVERTENCIA_DEFINITIVA}</Aviso>
          {estado.error ? <Aviso tono="peligro">{estado.error}</Aviso> : null}
        </form>
      </PanelLateral>

      <ConfirmacionConCodigo
        abierto={abierto && panelCodigoAbierto(estado)}
        onCerrar={cerrar}
        titulo="Revocar beca"
        paso={PASO_CODIGO}
        advertencia={ADVERTENCIA_DEFINITIVA}
        resumen={resumen}
        operacion="REVOCAR_BECA"
        recursoId={becaId}
        etiquetaConfirmar="Revocar beca"
        varianteConfirmar="peligro"
        onConfirmar={confirmar}
        onConfirmado={() => {
          operacion.current = null;
          despachar({ tipo: "reiniciar" });
          onCerrar();
          router.refresh();
        }}
      />
    </>
  );
}
