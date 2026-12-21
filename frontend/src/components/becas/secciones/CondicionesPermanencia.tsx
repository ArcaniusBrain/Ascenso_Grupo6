import type { ReactNode } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Estado, type TonoEstado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { EvaluacionPermanenciaBecarioDto } from "@/lib/contratos/s5-permanencia";
import { modeloPermanenciaBecario } from "@/lib/permanencia/becario";

/** Fila de Figma 09 («Fila/Condición»): la condición a la izquierda y su chip de estado a la derecha. */
function FilaCondicion({ etiqueta, texto, tono, ultima }: { etiqueta: ReactNode; texto: string; tono: TonoEstado; ultima: boolean }) {
  return (
    <div
      className={`flex items-center gap-4 py-4 text-cuerpo leading-[1.375rem] ${
        ultima ? "" : "border-b border-[var(--color-border-default)]"
      }`}
    >
      <span className="min-w-0 flex-1 font-semibold text-[var(--color-text-primary)]">{etiqueta}</span>
      <Estado texto={texto} tono={tono} />
    </div>
  );
}

/**
 * «Condiciones de permanencia» de «Mi beca» (Figma 09, nodo 26:746; HU-25.2 pasos 6 y 7): el resultado de la última
 * evaluación con una fila por condición, el incumplimiento con su consecuencia y siguiente paso, el aviso de una beca
 * revocada y las evaluaciones anteriores. Solo lectura y solo para el becario titular (S5 responde 404 a cualquier
 * otra persona, E6). No muestra la justificación interna del coordinador.
 */
export async function CondicionesPermanencia({ ctx }: { ctx: ContextoSeccion }) {
  const respuesta = await obtenerDelServicio<EvaluacionPermanenciaBecarioDto[]>(
    `/api/v1/seguimiento/mis-evaluaciones-permanencia?becaId=${encodeURIComponent(ctx.beca.becaId)}`,
    "No se pudo consultar las condiciones de permanencia."
  );
  const modelo = modeloPermanenciaBecario(respuesta);
  if (modelo.tipo === "oculta") {
    return null;
  }

  return (
    <SeccionPanel titulo="Condiciones de permanencia">
      {modelo.tipo === "error" ? (
        <Aviso tono="peligro" className="mt-4">
          {modelo.mensaje}
        </Aviso>
      ) : modelo.tipo === "vacia" ? (
        <p className="py-5 text-cuerpo text-[var(--color-text-secondary)]">{modelo.texto}</p>
      ) : (
        <div className="flex flex-col">
          <p className="pt-3 text-etiqueta text-[var(--color-text-muted)]">
            Evaluación del periodo {modelo.ultima.periodo}: {modelo.ultima.resultado.toLowerCase()}
          </p>
          {modelo.ultima.filas.map((f, i) => (
            <FilaCondicion
              key={f.condicion}
              etiqueta={f.condicion}
              texto={f.texto}
              tono={f.tono}
              ultima={i === modelo.ultima.filas.length - 1 && !modelo.ultima.incumplimiento}
            />
          ))}

          {modelo.ultima.incumplimiento ? (
            <div className="flex flex-col">
              <FilaDato conBorde etiqueta="Condición incumplida" valor={modelo.ultima.incumplimiento.condiciones} />
              <FilaDato conBorde etiqueta="Periodo" valor={modelo.ultima.periodo} />
              <FilaDato
                conBorde={Boolean(modelo.ultima.incumplimiento.siguientePaso)}
                etiqueta="Consecuencia"
                valor={modelo.ultima.incumplimiento.consecuencia}
              />
              {modelo.ultima.incumplimiento.siguientePaso ? (
                <FilaDato etiqueta="Siguiente paso" valor={modelo.ultima.incumplimiento.siguientePaso} />
              ) : null}
            </div>
          ) : null}

          {modelo.ultima.mensajeCumple ? (
            <p className="pt-4 text-cuerpo text-[var(--color-text-secondary)]">{modelo.ultima.mensajeCumple}</p>
          ) : null}
          {modelo.ultima.avisoRevocacion ? (
            <Aviso tono="alerta" className="mt-4">
              {modelo.ultima.avisoRevocacion}
            </Aviso>
          ) : null}

          {modelo.anteriores.length > 0 ? (
            <div className="flex flex-col pt-8">
              <h3 className="border-b border-[var(--color-border-strong)] pb-2 font-display text-h3 font-semibold text-[var(--color-text-primary)]">
                Evaluaciones anteriores
              </h3>
              {modelo.anteriores.map((a, i) => (
                <FilaCondicion
                  key={a.clave}
                  etiqueta={`Periodo ${a.periodo}`}
                  texto={a.resultado}
                  tono={a.tono}
                  ultima={i === modelo.anteriores.length - 1}
                />
              ))}
            </div>
          ) : null}
        </div>
      )}
    </SeccionPanel>
  );
}
