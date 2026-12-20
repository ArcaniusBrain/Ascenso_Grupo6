"use client";

import { useEffect, useReducer, useRef } from "react";
import { X } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CasillasCodigo } from "@/components/ui/CasillasCodigo";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";
import {
  NOTA_REGISTRO_DECISIONES,
  crearSolicitudDesafio,
  estadoInicial,
  mensajeDeError,
  puedeConfirmar,
  reducirConfirmacion,
  type CanalCodigo,
  type DesafioOtp,
  type OperacionSensible,
} from "@/lib/otp/confirmacion";

export interface DatoResumen {
  etiqueta: string;
  valor: string;
}

/**
 * Panel lateral «Confirmar con código» (Figma 10, nodo 29:788): resumen de la operación, canal, seis casillas,
 * «Reenviar código», Cancelar y Confirmar. En pantallas angostas ocupa la pantalla completa. Muestra el mensaje del
 * sistema tal cual si el código no es válido o venció (design §7 y §12).
 */
export function ConfirmacionConCodigo({
  abierto,
  onCerrar,
  titulo,
  resumen,
  operacion,
  recursoId,
  etiquetaConfirmar,
  varianteConfirmar = "primario",
  onConfirmar,
  onConfirmado,
  nota = NOTA_REGISTRO_DECISIONES,
}: {
  abierto: boolean;
  onCerrar: () => void;
  titulo: string;
  resumen: DatoResumen[];
  operacion: OperacionSensible;
  recursoId: string;
  etiquetaConfirmar: string;
  varianteConfirmar?: "primario" | "peligro";
  /** Ejecuta la operación con el desafío y el código. Si lanza, se muestra el mensaje del sistema. */
  onConfirmar: (challengeId: string, codigo: string) => Promise<void>;
  onConfirmado?: () => void;
  nota?: string;
}) {
  const [estado, despachar] = useReducer(reducirConfirmacion, undefined, () => estadoInicial());
  const tituloId = useRef(`confirmacion-${Math.random().toString(36).slice(2)}`).current;

  useEffect(() => {
    if (!abierto) {
      despachar({ tipo: "reiniciar" });
      return;
    }
    function cerrarConEscape(e: KeyboardEvent) {
      if (e.key === "Escape" && estado.fase !== "confirmando") {
        onCerrar();
      }
    }
    window.addEventListener("keydown", cerrarConEscape);
    return () => window.removeEventListener("keydown", cerrarConEscape);
  }, [abierto, onCerrar, estado.fase]);

  if (!abierto) {
    return null;
  }

  async function pedirCodigo(canal: CanalCodigo) {
    despachar({ tipo: "pedirCodigo" });
    try {
      const desafio = await llamarApiBff<DesafioOtp>("/api/v1/otp/challenges", {
        method: "POST",
        body: crearSolicitudDesafio(operacion, recursoId, canal),
      });
      despachar({ tipo: "codigoEnviado", desafio });
    } catch (error) {
      despachar({ tipo: "fallo", mensaje: mensajeDeError(error) });
    }
  }

  async function confirmar() {
    if (!puedeConfirmar(estado) || !estado.desafio) {
      return;
    }
    despachar({ tipo: "confirmar" });
    try {
      await onConfirmar(estado.desafio.challengeId, estado.codigo);
      despachar({ tipo: "confirmado" });
      onConfirmado?.();
    } catch (error) {
      despachar({ tipo: "fallo", mensaje: mensajeDeError(error) });
    }
  }

  const ocupado = estado.fase === "pidiendoCodigo" || estado.fase === "confirmando";

  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-[var(--color-bg-brand-strong)]/60" role="presentation">
      <section
        role="dialog"
        aria-modal="true"
        aria-labelledby={tituloId}
        className="flex h-full w-full flex-col gap-8 overflow-y-auto bg-[var(--color-bg-surface)] px-6 py-10 shadow-[0_0.0625rem_0.125rem_#0e21400f,0_0.75rem_2rem_#0e21401f] md:max-w-[35rem] md:justify-center md:px-16 md:py-12"
      >
        <header className="flex items-start gap-4">
          <h2 id={tituloId} className="flex-1 font-display text-h1 font-bold md:text-display">
            {titulo}
          </h2>
          <button
            type="button"
            onClick={onCerrar}
            disabled={estado.fase === "confirmando"}
            aria-label="Cerrar"
            className="ascenso-focus inline-flex size-9 shrink-0 cursor-pointer items-center justify-center rounded-[var(--radius-sm)] text-[var(--color-text-secondary)] hover:bg-[var(--color-bg-subtle)]"
          >
            <X className="size-6" aria-hidden="true" />
          </button>
        </header>

        <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
          {resumen.map((d) => (
            <FilaDato key={d.etiqueta} etiqueta={d.etiqueta} valor={d.valor} />
          ))}
        </div>

        {estado.fase === "confirmado" ? (
          <Aviso tono="exito">Operación confirmada.</Aviso>
        ) : estado.fase === "elegirCanal" || estado.fase === "pidiendoCodigo" ? (
          <fieldset className="flex flex-col gap-4">
            <legend className="pb-4 text-cuerpo text-[var(--color-text-secondary)]">
              ¿Dónde quieres recibir el código de 6 dígitos?
            </legend>
            <div className="flex gap-3">
              {(["CORREO", "SMS"] as const).map((canal) => (
                <label
                  key={canal}
                  className={`flex flex-1 cursor-pointer items-center gap-2 rounded-[var(--radius-md)] border px-4 py-3 text-cuerpo ${
                    estado.canal === canal ? "border-2 border-[var(--color-border-brand)]" : "border-[var(--color-border-strong)]"
                  }`}
                >
                  <input
                    type="radio"
                    name={`${tituloId}-canal`}
                    value={canal}
                    checked={estado.canal === canal}
                    onChange={() => despachar({ tipo: "elegirCanal", canal })}
                  />
                  {canal === "CORREO" ? "Correo" : "SMS"}
                </label>
              ))}
            </div>
            <Boton variante="secundario" cargando={estado.fase === "pidiendoCodigo"} onClick={() => pedirCodigo(estado.canal)}>
              Enviar código
            </Boton>
          </fieldset>
        ) : (
          <div className="flex flex-col gap-4">
            <p className="text-cuerpo text-[var(--color-text-secondary)]">
              Ingresa el código de 6 dígitos que enviamos a tu {estado.canal === "CORREO" ? "correo" : "teléfono"}.
            </p>
            <CasillasCodigo
              valor={estado.codigo}
              onChange={(codigo) => despachar({ tipo: "escribir", codigo })}
              disabled={estado.fase === "confirmando"}
            />
            <div className="flex justify-center">
              <Boton variante="terciario" disabled={ocupado} onClick={() => pedirCodigo(estado.canal)}>
                Reenviar código
              </Boton>
            </div>
          </div>
        )}

        {estado.error ? <Aviso tono="peligro">{estado.error}</Aviso> : null}

        <div className="flex flex-col-reverse gap-3 sm:flex-row">
          <Boton variante="secundario" anchoCompleto onClick={onCerrar} disabled={estado.fase === "confirmando"}>
            {estado.fase === "confirmado" ? "Cerrar" : "Cancelar"}
          </Boton>
          {estado.fase !== "confirmado" ? (
            <Boton
              variante={varianteConfirmar}
              anchoCompleto
              disabled={!puedeConfirmar(estado)}
              cargando={estado.fase === "confirmando"}
              onClick={confirmar}
            >
              {etiquetaConfirmar}
            </Boton>
          ) : null}
        </div>

        <p className="text-pequeno text-[var(--color-text-muted)]">{nota}</p>
      </section>
    </div>
  );
}
