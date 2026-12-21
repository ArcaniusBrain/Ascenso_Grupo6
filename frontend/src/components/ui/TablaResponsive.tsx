import type { ReactNode } from "react";

export interface ColumnaTabla<T> {
  id: string;
  encabezado: string;
  celda: (fila: T) => ReactNode;
  /** Columna que ocupa el espacio sobrante (el dato principal, por ejemplo el nombre). */
  principal?: boolean;
  alineacion?: "inicio" | "fin";
  /** Ancho en la tabla, en rem (Figma 10 usa anchos fijos salvo la columna principal). */
  anchoRem?: number;
}

/**
 * Tabla de Figma 10 (encabezado con borde de 2 px, filas separadas por 1 px) que por debajo de `md` se muestra como una
 * tarjeta por fila, con la etiqueta de cada dato y las mismas acciones (design §3).
 */
export function TablaResponsive<T>({
  columnas,
  filas,
  claveFila,
  acciones,
  vacio,
  titulo,
  anchoAccionesRem,
}: {
  columnas: ColumnaTabla<T>[];
  filas: readonly T[];
  claveFila: (fila: T) => string;
  acciones?: (fila: T) => ReactNode;
  vacio: ReactNode;
  titulo?: string;
  /** Ancho de la columna de acciones en la tabla, en rem (Figma fija, por ejemplo, 7,5 o 10 rem). */
  anchoAccionesRem?: number;
}) {
  if (filas.length === 0) {
    return <div className="py-6 text-cuerpo text-[var(--color-text-secondary)]">{vacio}</div>;
  }

  const ancho = (c: ColumnaTabla<T>) => (c.principal || !c.anchoRem ? undefined : { width: `${c.anchoRem}rem` });

  return (
    <>
      <table className="hidden w-full border-collapse md:table" aria-label={titulo}>
        <thead>
          <tr className="border-b-2 border-[var(--color-border-strong)]">
            {columnas.map((c) => (
              <th
                key={c.id}
                scope="col"
                style={ancho(c)}
                className={`py-3 pr-4 text-etiqueta font-medium text-[var(--color-text-muted)] ${
                  c.alineacion === "fin" ? "text-right" : "text-left"
                }`}
              >
                {c.encabezado}
              </th>
            ))}
            {acciones ? (
              <th scope="col" className="py-3 text-right" style={anchoAccionesRem ? { width: `${anchoAccionesRem}rem` } : undefined}>
                <span className="sr-only">Acciones</span>
              </th>
            ) : null}
          </tr>
        </thead>
        <tbody>
          {filas.map((fila) => (
            <tr key={claveFila(fila)} className="border-b border-[var(--color-border-default)] last:border-b-0">
              {columnas.map((c) => (
                <td
                  key={c.id}
                  style={ancho(c)}
                  className={`py-3 pr-4 text-cuerpo align-middle ${
                    c.principal ? "font-semibold text-[var(--color-text-primary)]" : "text-[var(--color-text-secondary)]"
                  } ${c.alineacion === "fin" ? "text-right" : ""}`}
                >
                  {c.celda(fila)}
                </td>
              ))}
              {acciones ? <td className="py-3 text-right align-middle">{acciones(fila)}</td> : null}
            </tr>
          ))}
        </tbody>
      </table>

      <ul className="flex flex-col md:hidden" aria-label={titulo}>
        {filas.map((fila) => (
          <li key={claveFila(fila)} className="flex flex-col gap-2 border-b border-[var(--color-border-default)] py-4 last:border-b-0">
            <dl className="flex flex-col gap-1">
              {columnas.map((c) => (
                <div key={c.id} className="flex items-start justify-between gap-4 text-cuerpo">
                  <dt className="text-[var(--color-text-muted)]">{c.encabezado}</dt>
                  <dd className={`text-right ${c.principal ? "font-semibold text-[var(--color-text-primary)]" : "text-[var(--color-text-secondary)]"}`}>
                    {c.celda(fila)}
                  </dd>
                </div>
              ))}
            </dl>
            {acciones ? <div className="flex flex-wrap justify-end gap-2 pt-1">{acciones(fila)}</div> : null}
          </li>
        ))}
      </ul>
    </>
  );
}
