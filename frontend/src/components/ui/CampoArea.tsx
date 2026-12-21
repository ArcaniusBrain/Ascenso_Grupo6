import { useId, type TextareaHTMLAttributes } from "react";

export interface CampoAreaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  etiqueta: string;
  ayuda?: string;
  error?: string;
}

/** Texto largo (justificaciones, motivos, explicaciones) con el mismo estilo que `Campo`. */
export function CampoArea({ etiqueta, ayuda, error, id, className = "", rows = 4, ...rest }: CampoAreaProps) {
  const autoId = useId();
  const areaId = id ?? autoId;
  const hayError = Boolean(error);

  return (
    <div className={`flex w-full flex-col gap-2 ${className}`}>
      <label htmlFor={areaId} className="text-etiqueta font-medium text-[var(--color-text-secondary)]">
        {etiqueta}
      </label>
      <textarea
        id={areaId}
        rows={rows}
        aria-invalid={hayError}
        aria-describedby={hayError ? `${areaId}-error` : ayuda ? `${areaId}-ayuda` : undefined}
        className={`ascenso-focus w-full resize-y rounded-[var(--radius-md)] border bg-[var(--color-bg-surface)] px-3 py-3 text-cuerpo text-[var(--color-text-primary)] placeholder:text-[var(--color-text-disabled)] ${
          hayError
            ? "border-[var(--color-bg-danger)]"
            : "border-[var(--color-border-strong)] hover:border-[var(--gris-500)] focus:border-[var(--color-border-brand)]"
        } disabled:cursor-not-allowed disabled:bg-[var(--color-bg-muted)]`}
        {...rest}
      />
      {hayError ? (
        <p id={`${areaId}-error`} className="text-pequeno text-[var(--color-text-danger)]">
          {error}
        </p>
      ) : ayuda ? (
        <p id={`${areaId}-ayuda`} className="text-pequeno text-[var(--color-text-muted)]">
          {ayuda}
        </p>
      ) : null}
    </div>
  );
}
