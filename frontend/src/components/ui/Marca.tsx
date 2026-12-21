export function MarcaIsotipo({ className = "" }: { className?: string }) {
  return (
    <span
      aria-hidden="true"
      className={`inline-flex size-8 shrink-0 items-end justify-center rounded-[var(--radius-sm)] bg-[var(--color-bg-brand)] py-[0.4375rem] ${className}`}
    >
      <span className="size-1.5 bg-white" />
      <span className="h-3 w-1.5 bg-white" />
      <span className="h-4.5 w-1.5 bg-white" />
    </span>
  );
}

export function MarcaLogo({
  variante = "oscuro",
  className = "",
}: {
  variante?: "oscuro" | "claro";
  className?: string;
}) {
  const colorTexto =
    variante === "oscuro"
      ? "text-[var(--color-text-on-brand)]"
      : "text-[var(--color-text-primary)]";

  return (
    <span className={`inline-flex items-center gap-3 ${className}`}>
      <MarcaIsotipo />
      <span
        className={`font-display text-h2 font-semibold leading-[1.625rem] tracking-[-0.01em] ${colorTexto}`}
      >
        Ascenso
      </span>
    </span>
  );
}
