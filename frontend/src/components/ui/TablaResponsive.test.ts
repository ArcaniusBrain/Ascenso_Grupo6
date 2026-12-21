import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";

interface Fila {
  id: string;
  nombre: string;
  monto: string;
}

const columnas: ColumnaTabla<Fila>[] = [
  { id: "nombre", encabezado: "Becario", principal: true, celda: (f) => f.nombre },
  { id: "monto", encabezado: "Monto", anchoRem: 8, alineacion: "fin", celda: (f) => f.monto },
];

function pintar(filas: Fila[]) {
  return renderToStaticMarkup(
    createElement(TablaResponsive<Fila>, {
      columnas,
      filas,
      claveFila: (f) => f.id,
      vacio: "Sin becas.",
      titulo: "Becas",
      acciones: (f) => createElement("a", { href: `/becas/${f.id}` }, "Ver beca"),
    })
  );
}

describe("TablaResponsive", () => {
  it("pinta la tabla para pantallas anchas y una tarjeta por fila para angostas", () => {
    const html = pintar([
      { id: "b1", nombre: "María Rodríguez", monto: "$ 500" },
      { id: "b2", nombre: "José Pérez", monto: "$ 450" },
    ]);

    expect(html).toContain('class="hidden w-full border-collapse md:table"');
    expect(html).toContain('<ul class="flex flex-col md:hidden"');
    // Cada dato aparece en la tabla y en la tarjeta, con la etiqueta de su columna en la tarjeta.
    expect(html.match(/María Rodríguez/g)).toHaveLength(2);
    expect(html.match(/<dt[^>]*>Monto<\/dt>/g)).toHaveLength(2);
    expect(html.match(/href="\/becas\/b2"/g)).toHaveLength(2);
    // Anchos en rem; la columna principal ocupa el espacio sobrante.
    expect(html).toContain("width:8rem");
    expect(html).not.toMatch(/\d+px/);
  });

  it("sin filas muestra el texto de vacío", () => {
    const html = pintar([]);
    expect(html).toContain("Sin becas.");
    expect(html).not.toContain("<table");
  });
});

describe("TablaResponsive: ancho de la columna de acciones", () => {
  it("fija el ancho en rem cuando se pide", () => {
    const html = renderToStaticMarkup(
      createElement(TablaResponsive<Fila>, {
        columnas,
        filas: [{ id: "b1", nombre: "María", monto: "$ 1" }],
        claveFila: (f) => f.id,
        vacio: "Sin becas.",
        acciones: () => createElement("a", { href: "#" }, "Ver"),
        anchoAccionesRem: 7.5,
      })
    );
    expect(html).toContain("width:7.5rem");
  });
});
