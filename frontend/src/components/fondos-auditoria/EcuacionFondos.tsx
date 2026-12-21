import { Fragment } from "react";
import type { TerminoEcuacion } from "@/lib/fondos-auditoria/estadoFinanciero";

/**
 * Ecuación de la franja (Figma 16 · `78:2433`): «Presupuesto total − Comprometido − Desembolsado = Disponible», con el
 * resultado en el tamaño mayor. Desde `lg` va en una fila; debajo, una cifra por fila. Los signos son decorativos
 * (`aria-hidden`): cada cifra ya lleva su etiqueta.
 */
export function EcuacionFondos({ terminos, nota }: { terminos: TerminoEcuacion[]; nota?: string }) {
  return (
    <div className="flex flex-col gap-4 md:pb-12">
      <div className="flex flex-col gap-4 lg:flex-row lg:flex-wrap lg:items-end lg:gap-6">
        {terminos.map((t, i) => (
          <Fragment key={t.id}>
            {i > 0 ? (
              <span
                aria-hidden="true"
                className="font-display text-h1 font-bold leading-none text-[var(--color-text-on-brand-muted)] lg:text-display lg:leading-[3rem]"
              >
                {t.resultado ? "=" : "−"}
              </span>
            ) : null}
            <div className="flex min-w-0 flex-col gap-1">
              <p className="text-etiqueta font-medium leading-[1.125rem] text-[var(--color-text-on-brand-muted)]">
                {t.etiqueta}
              </p>
              <p
                className={`font-display font-bold text-white ${
                  t.resultado
                    ? "text-[2.75rem] leading-[3rem] tracking-[-0.03em] xl:text-[4.5rem] xl:leading-[4.5rem]"
                    : "text-[2rem] leading-[2.5rem] tracking-[-0.02em] xl:text-display xl:leading-[3rem]"
                } break-words`}
              >
                {t.valor}
              </p>
            </div>
          </Fragment>
        ))}
      </div>
      {nota ? <p className="text-pequeno leading-[1.125rem] text-[var(--color-text-on-brand-muted)]">{nota}</p> : null}
    </div>
  );
}
