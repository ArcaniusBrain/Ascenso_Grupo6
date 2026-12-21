"use client";

import { useEffect, useId, useReducer, useState, type ReactNode } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CasillasCodigo } from "@/components/ui/CasillasCodigo";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import {
  NOTA_REGISTRO_DECISIONES,
  crearSolicitudDesafio,
  estadoInicial,
  mensajeDeError,
  puedeConfirmar,
  reducirConfirmacion,
  textoVigencia,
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
  paso,
  advertencia,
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
  /** Paso de un flujo de varios pasos, por ejemplo «Paso 2 de 2 · Código» (Figma 20). */
  paso?: string;
  /** Advertencia que se repite junto al código, por ejemplo que la revocación es definitiva (Figma 20). */
  advertencia?: ReactNode;
}) {
  const [estado, despachar] = useReducer(reducirConfirmacion, undefined, () => estadoInicial());
  const nombreCanal = useId();
  const [vigencia, setVigencia] = useState<string | null>(null);

  useEffect(() => {
    if (!abierto) {
      despachar({ tipo: "reiniciar" });
    }
  }, [abierto]);

  async function pedirCodigo(canal: CanalCodigo) {
    despachar({ tipo: "pedirCodigo" });
    try {
      const desafio = await llamarApiBff<DesafioOtp>("/api/v1/otp/challenges", {
        method: "POST",
        body: crearSolicitudDesafio(operacion, recursoId, canal),
      });
      despachar({ tipo: "codigoEnviado", desafio });
      setVigencia(textoVigencia(desafio.expiraEnUtc, Date.now()));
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
    <PanelLateral
      abierto={abierto}
      onCerrar={onCerrar}
      titulo={titulo}
      antetitulo={paso}
      bloquearCierre={estado.fase === "confirmando"}
      pie={
        <>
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
        </>
      }
    >
        <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
          {resumen.map((d) => (
            <FilaDato key={d.etiqueta} etiqueta={d.etiqueta} valor={d.valor} />
          ))}
        </div>

        {/* Figma 20: la advertencia va después del resumen y antes del código. */}
        {advertencia ? <Aviso tono="alerta">{advertencia}</Aviso> : null}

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
                    name={nombreCanal}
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
              {vigencia ? ` ${vigencia}` : null}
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
    </PanelLateral>
  );
}
