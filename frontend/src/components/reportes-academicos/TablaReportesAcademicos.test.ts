import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { TablaReportesAcademicos } from "@/components/reportes-academicos/TablaReportesAcademicos";
import type { ReporteAcademicoDto } from "@/lib/contratos/s5-reportes-academicos";

const reporte: ReporteAcademicoDto = {
  reporteId: "r1",
  becaId: "b1",
  codigoPeriodo: "2026-2",
  promedio: 15,
  materiasAprobadas: 5,
  materiasReprobadas: 0,
  estadoMatricula: "Inscrito",
  estadoMatriculaClasificado: "INSCRITO",
  origen: "ENLACE_UNIVERSIDAD",
  origenDescripcion: "Universidad del Norte",
  autorId: "enlace-a",
  entregadoUtc: "2027-02-22T14:00:00Z",
  tardio: true,
};

describe("tabla de reportes académicos (HU-24.2 Escenario 5)", () => {
  it("muestra el origen y la entrega tardía, sin botones ni opciones de editar o eliminar", () => {
    const html = renderToStaticMarkup(createElement(TablaReportesAcademicos, { reportes: [reporte] }));

    expect(html).toContain("Universidad del Norte");
    expect(html).toContain("Entrega tardía");
    expect(html).not.toContain("<button");
    expect(html).not.toMatch(/editar|eliminar/i);
  });

  it("sin reportes muestra el estado vacío", () => {
    const html = renderToStaticMarkup(createElement(TablaReportesAcademicos, { reportes: [] }));
    expect(html).toContain("Todavía no hay reportes académicos de esta beca.");
  });
});
