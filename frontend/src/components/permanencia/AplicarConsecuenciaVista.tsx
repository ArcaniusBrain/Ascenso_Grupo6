"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Lock } from "lucide-react";
import { EnlaceTerciario } from "@/components/permanencia/EnlaceTerciario";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { ConfirmacionConCodigo } from "@/components/ui/ConfirmacionConCodigo";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { ErrorApiAscenso, llamarApiBff } from "@/lib/bff/client";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import type { ConsecuenciaAplicadaDto, OpcionesConsecuenciaDto } from "@/lib/contratos/s4-permanencia";
import { NOTA_REGISTRO_DECISIONES, mensajeDeError } from "@/lib/otp/confirmacion";
import {
  casoResuelto,
  cuerpoAplicacion,
  cuerpoValidacion,
  esSuspension,
  formularioVacio,
  huellaFormulario,
  intentoPara,
  opcionesDisponibles,
  reaccionErrorAplicar,
  requiereCodigo,
  textoExito,
  validarFormulario,
  type FormularioConsecuencia,
  type IntentoAplicacion,
} from "@/lib/permanencia/consecuencia";
import { etiquetaConsecuencia } from "@/lib/permanencia/etiquetas";

/** Texto técnico: S4 no ofrece ninguna consecuencia (la política no contempla ninguna que el estado admita). */
const SIN_CONSECUENCIAS_DISPONIBLES = "La política vigente del programa no contempla consecuencias aplicables a esta beca.";

/**
 * Detalle de la opción «Revocación» (Figma 25, «Bloque/Opción de consecuencia», variante Peligro). Texto propuesto por el
 * diseño: la revocación se confirma con el código de un solo uso (HU-22.1, `APLICAR_CONSECUENCIA_REVOCATORIA`).
 */
const DETALLE_REVOCACION = "Se confirma con código";

/** Advertencia del panel de código al revocar (HU-25.2, regla transversal y FA-5): la beca revocada no se reactiva. */
const ADVERTENCIA_REVOCACION = "La beca no se reactiva; para continuar, la persona debe postular de nuevo.";

/*
 * Tarjeta seleccionable de Figma 25 («Bloque/Opción de consecuencia»): borde de 1 px que pasa a 2 px de marca al
 * marcarla; la revocación lleva tratamiento de peligro y su borde marcado es rojo. El rojo usa `--color-bg-danger`, del
 * mismo valor que `color-border-danger` de Figma, que `globals.css` no define.
 */
function claseTarjeta(marcada: boolean, peligro: boolean): string {
  const borde = !marcada
    ? "border border-[var(--color-border-strong)]"
    : peligro
      ? "border-2 border-[var(--color-bg-danger)]"
      : "border-2 border-[var(--color-border-brand)]";
  return `flex flex-1 cursor-pointer items-center gap-3 rounded-[var(--radius-md)] bg-[var(--color-bg-surface)] px-4 py-3 ${borde}`;
}

/** Radio de Figma (18 px, borde de 1,5 px que pasa a 5 px de color al marcarlo) sobre el `input` nativo. */
function claseRadio(peligro: boolean): string {
  return `ascenso-focus size-[1.125rem] shrink-0 cursor-pointer appearance-none rounded-full border-[0.09375rem] border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] checked:border-[0.3125rem] ${
    peligro ? "checked:border-[var(--color-bg-danger)]" : "checked:border-[var(--color-border-brand)]"
  }`;
}

function aErrorPlano(err: unknown): { status: number; code?: string; message: string } {
  return err instanceof ErrorApiAscenso
    ? { status: err.status, code: err.code, message: err.message }
    : { status: 0, message: mensajeDeError(err) };
}

/**
 * Aplicar la consecuencia de un incumplimiento (RF-25 · HU-25.2 pasos 2 a 5; design §2 y §6). Solo las consecuencias que
 * ofrece S4, en orden de gravedad y sin secuencia obligatoria (R41), como tarjetas seleccionables (Figma 25). La
 * revocación se valida sin código y se confirma en el panel «Confirmar revocación» (Figma 25, `Bloque/Confirmar
 * revocación`; `APLICAR_CONSECUENCIA_REVOCATORIA`). Mientras el código no se valida, la beca se muestra en su estado
 * anterior.
 */
export function AplicarConsecuenciaVista({
  becaId,
  evaluacionId,
  opciones,
  becario,
  programa,
}: {
  becaId: string;
  evaluacionId: string;
  opciones: OpcionesConsecuenciaDto;
  becario: string;
  programa: string;
}) {
  const router = useRouter();
  const [form, setForm] = useState<FormularioConsecuencia>(formularioVacio);
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [intento, setIntento] = useState<IntentoAplicacion | null>(null);
  const [panelAbierto, setPanelAbierto] = useState(false);
  const [aplicada, setAplicada] = useState<ConsecuenciaAplicadaDto | null>(null);

  const disponibles = opcionesDisponibles(opciones);
  const estadoBeca = aplicada?.estado ?? opciones.estadoBeca;
  const rutaAplicar = `/api/v1/becas/${encodeURIComponent(becaId)}/consecuencias`;

  function cambiar(cambios: Partial<FormularioConsecuencia>) {
    setForm((f) => ({ ...f, ...cambios }));
    setError(null);
  }

  function manejarError(err: unknown) {
    const reaccion = reaccionErrorAplicar(aErrorPlano(err));
    setError(reaccion.mensaje);
    if (reaccion.recargar) {
      // E10 y FA-6: las opciones vuelven con el estado vigente de la beca.
      router.refresh();
    }
  }

  async function enviar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const problema = validarFormulario(form);
    if (problema) {
      setError(problema);
      return;
    }
    const actual = intentoPara(intento, huellaFormulario(evaluacionId, form), () => crypto.randomUUID());
    setIntento(actual);
    setEnviando(true);
    setError(null);
    try {
      if (requiereCodigo(form)) {
        // HU-22.1 FA-2: primero se comprueba que procede; sin motivo no se pide ni se envía el código.
        await llamarApiBff<void>(`${rutaAplicar}/validar`, { method: "POST", body: cuerpoValidacion(evaluacionId, form) });
        setPanelAbierto(true);
      } else {
        const resultado = await llamarApiBff<ConsecuenciaAplicadaDto>(rutaAplicar, {
          method: "POST",
          body: cuerpoAplicacion(evaluacionId, form, actual.operationId),
        });
        setAplicada(resultado);
        router.refresh();
      }
    } catch (err) {
      manejarError(err);
    } finally {
      setEnviando(false);
    }
  }

  async function confirmarRevocacion(challengeId: string, codigo: string) {
    try {
      const resultado = await llamarApiBff<ConsecuenciaAplicadaDto>(rutaAplicar, {
        method: "POST",
        body: cuerpoAplicacion(evaluacionId, form, intento?.operationId ?? crypto.randomUUID(), { challengeId, codigo }),
      });
      setAplicada(resultado);
    } catch (err) {
      // Código inválido, vencido o bloqueado (E7, E12): el mensaje va en el panel y el estado no cambia.
      const reaccion = reaccionErrorAplicar(aErrorPlano(err));
      if (reaccion.recargar) {
        router.refresh();
      }
      throw err;
    }
  }

  const resuelto = aplicada !== null || casoResuelto(opciones);

  return (
    <div className="flex flex-col gap-6">
      <EnlaceTerciario href="/permanencia" className="-ml-4 w-fit">
        Volver a Permanencia
      </EnlaceTerciario>

      <div className="grid gap-12 lg:grid-cols-[minmax(0,1fr)_22.5rem] lg:gap-16">
        <div className="flex flex-col gap-6">
          {resuelto ? (
            <SeccionPanel titulo="Consecuencia aplicada">
              <div className="flex flex-col gap-4 pt-4">
                {aplicada ? <Aviso tono="exito">{textoExito(aplicada)}</Aviso> : null}
                <div>
                  <FilaDato
                    conBorde
                    etiqueta="Consecuencia"
                    valor={etiquetaConsecuencia(aplicada?.consecuencia ?? opciones.consecuenciaAplicada)}
                  />
                  <FilaDato
                    etiqueta="Estado de la beca"
                    valor={<Estado texto={etiquetaEstadoBeca(estadoBeca)} tono={tonoEstadoBeca(estadoBeca)} />}
                  />
                </div>
                <p className="text-pequeno text-[var(--color-text-muted)]">{NOTA_REGISTRO_DECISIONES}</p>
                <EnlaceTerciario href="/permanencia" className="-ml-4 w-fit">
                  Volver a Permanencia
                </EnlaceTerciario>
              </div>
            </SeccionPanel>
          ) : (
            <SeccionPanel titulo="Consecuencia">
              {disponibles.length === 0 ? (
                <div className="flex flex-col gap-4 pt-4">
                  {error ? <Aviso tono="peligro">{error}</Aviso> : null}
                  <Aviso tono="info">{SIN_CONSECUENCIAS_DISPONIBLES}</Aviso>
                </div>
              ) : (
                <form onSubmit={enviar} className="flex flex-col gap-6 pt-2">
                  <fieldset className="flex flex-col gap-3">
                    <legend className="pb-3 text-cuerpo text-[var(--color-text-secondary)]">
                      Elige la consecuencia que contempla la política del programa. Van de menor a mayor gravedad y puedes
                      elegir cualquiera.
                    </legend>
                    <div className="flex flex-col gap-3 sm:flex-row sm:items-stretch">
                      {disponibles.map((op) => {
                        const marcada = form.consecuencia === op.codigo;
                        const peligro = requiereCodigo({ consecuencia: op.codigo });
                        return (
                          <label key={op.codigo} className={claseTarjeta(marcada, peligro)}>
                            <input
                              type="radio"
                              name="consecuencia"
                              value={op.codigo}
                              className={claseRadio(peligro)}
                              checked={marcada}
                              onChange={() => cambiar({ consecuencia: op.codigo })}
                            />
                            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                              <span className="text-cuerpo leading-[1.375rem] text-[var(--color-text-primary)]">{op.etiqueta}</span>
                              {peligro ? (
                                <span className="inline-flex items-center gap-1 text-pequeno text-[var(--color-text-danger)]">
                                  <Lock className="size-3.5 shrink-0" aria-hidden="true" />
                                  {DETALLE_REVOCACION}
                                </span>
                              ) : null}
                            </span>
                          </label>
                        );
                      })}
                    </div>
                  </fieldset>

                  <div className="grid items-start gap-6 md:grid-cols-2">
                    <CampoArea
                      etiqueta="Siguiente paso para el becario"
                      rows={3}
                      value={form.siguientePaso}
                      onChange={(e) => cambiar({ siguientePaso: e.target.value })}
                    />
                    <CampoArea
                      etiqueta="Motivo"
                      rows={3}
                      ayuda="Queda en el registro de decisiones."
                      value={form.motivo}
                      onChange={(e) => cambiar({ motivo: e.target.value })}
                    />
                  </div>

                  {esSuspension(form) ? (
                    <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:gap-6">
                      <div className="w-full sm:w-80">
                        <CampoFecha
                          etiqueta="Fecha de revisión"
                          value={form.fechaRevision}
                          disabled={form.indefinida}
                          onChange={(e) => cambiar({ fechaRevision: e.target.value })}
                        />
                      </div>
                      <label className="flex cursor-pointer items-center gap-3 text-cuerpo text-[var(--color-text-primary)] sm:pb-[0.8125rem]">
                        <input
                          type="checkbox"
                          className="ascenso-focus size-4 accent-[var(--color-bg-brand)]"
                          checked={form.indefinida}
                          onChange={(e) => cambiar({ indefinida: e.target.checked })}
                        />
                        Suspensión indefinida
                      </label>
                    </div>
                  ) : null}

                  {error ? <Aviso tono="peligro">{error}</Aviso> : null}

                  <div>
                    <Boton type="submit" cargando={enviando} disabled={!form.consecuencia}>
                      Aplicar consecuencia
                    </Boton>
                  </div>
                  <p className="text-pequeno text-[var(--color-text-muted)]">{NOTA_REGISTRO_DECISIONES}</p>
                </form>
              )}
            </SeccionPanel>
          )}
        </div>

        <aside>
          <SeccionPanel titulo="Caso">
            <FilaDato conBorde etiqueta="Becario" valor={becario} />
            <FilaDato conBorde etiqueta="Programa" valor={programa} />
            <FilaDato conBorde etiqueta="Periodo" valor={opciones.codigoPeriodo} />
            <FilaDato conBorde etiqueta="Condición incumplida" valor={opciones.condicionesIncumplidas.join(", ")} />
            <FilaDato
              etiqueta="Estado de la beca"
              valor={<Estado texto={etiquetaEstadoBeca(estadoBeca)} tono={tonoEstadoBeca(estadoBeca)} />}
            />
          </SeccionPanel>
        </aside>
      </div>

      <ConfirmacionConCodigo
        abierto={panelAbierto}
        onCerrar={() => setPanelAbierto(false)}
        titulo="Confirmar revocación"
        paso="Paso 2 de 2 · Código"
        advertencia={ADVERTENCIA_REVOCACION}
        resumen={[
          { etiqueta: "Becario", valor: becario },
          { etiqueta: "Consecuencia", valor: etiquetaConsecuencia("REVOCACION") },
          { etiqueta: "Periodo", valor: opciones.codigoPeriodo },
          { etiqueta: "Condición incumplida", valor: opciones.condicionesIncumplidas.join(", ") },
        ]}
        operacion="APLICAR_CONSECUENCIA_REVOCATORIA"
        recursoId={becaId}
        etiquetaConfirmar="Revocar beca"
        varianteConfirmar="peligro"
        onConfirmar={confirmarRevocacion}
        onConfirmado={() => {
          setPanelAbierto(false);
          router.refresh();
        }}
      />
    </div>
  );
}
