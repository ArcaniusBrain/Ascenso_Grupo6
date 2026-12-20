"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { ArrowLeft } from "lucide-react";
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

function claseOpcion(marcada: boolean): string {
  return `flex cursor-pointer items-center gap-2 rounded-[var(--radius-md)] px-4 py-3 text-cuerpo ${
    marcada ? "border-2 border-[var(--color-border-brand)]" : "border border-[var(--color-border-strong)]"
  }`;
}

function aErrorPlano(err: unknown): { status: number; code?: string; message: string } {
  return err instanceof ErrorApiAscenso
    ? { status: err.status, code: err.code, message: err.message }
    : { status: 0, message: mensajeDeError(err) };
}

/**
 * Aplicar la consecuencia de un incumplimiento (RF-25 · HU-25.2 pasos 2 a 5; design §2 y §6). Solo las consecuencias que
 * ofrece S4, en orden de gravedad y sin secuencia obligatoria (R41). La revocación se valida sin código y se confirma con
 * el panel «Confirmar con código» (Figma 10, `APLICAR_CONSECUENCIA_REVOCATORIA`). Mientras el código no se valida, la
 * beca se muestra en su estado anterior.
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
                <Link href="/permanencia" className="ascenso-focus w-fit text-cuerpo font-semibold text-[var(--color-text-brand)] hover:underline">
                  Volver a Permanencia
                </Link>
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
                <form onSubmit={enviar} className="flex flex-col gap-6 pt-4">
                  <fieldset className="flex flex-col gap-3">
                    <legend className="pb-3 text-cuerpo text-[var(--color-text-secondary)]">
                      Elige la consecuencia que contempla la política del programa. Van de menor a mayor gravedad y puedes
                      elegir cualquiera.
                    </legend>
                    <div className="flex flex-col gap-3 sm:flex-row">
                      {disponibles.map((op) => (
                        <label key={op.codigo} className={`${claseOpcion(form.consecuencia === op.codigo)} sm:flex-1`}>
                          <input
                            type="radio"
                            name="consecuencia"
                            value={op.codigo}
                            checked={form.consecuencia === op.codigo}
                            onChange={() => cambiar({ consecuencia: op.codigo })}
                          />
                          {op.etiqueta}
                        </label>
                      ))}
                    </div>
                  </fieldset>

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

                  {esSuspension(form) ? (
                    <div className="flex flex-col gap-3">
                      <CampoFecha
                        etiqueta="Fecha de revisión"
                        value={form.fechaRevision}
                        disabled={form.indefinida}
                        onChange={(e) => cambiar({ fechaRevision: e.target.value })}
                      />
                      <label className="flex cursor-pointer items-center gap-3 text-cuerpo text-[var(--color-text-primary)]">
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
