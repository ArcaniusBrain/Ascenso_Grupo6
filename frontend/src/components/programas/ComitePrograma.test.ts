import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { AccesoComite, ComposicionComite } from "./ComitePrograma";

describe("HU-06.1 · detalle de programa", () => {
  it("E6 reserva la consulta al coordinador asignado", () => {
    const pintar = (roles: string[], programasAsignados: string[]) =>
      renderToStaticMarkup(createElement(AccesoComite, { programaId: "p", roles, programasAsignados }));
    expect(pintar(["FINANZAS"], ["p"])).toBe("");
    expect(pintar(["COORDINADOR"], ["otro"])).toContain("No tienes permiso para gestionar este programa.");
    expect(pintar(["COORDINADOR"], ["p"])).toContain("Consultar comité");
  });

  it("E1 y E9 identifica una sola jefatura, el autor y la fecha de Venezuela", () => {
    const html = renderToStaticMarkup(createElement(ComposicionComite, { actual: {
      id: "1", programaId: "p", autorId: "2", autor: "Carlos", version: 0,
      modificadoEnUtc: "2026-10-11T02:00:00Z",
      miembros: [{ usuarioId: "3", nombre: "Ana", esJefatura: false },
        { usuarioId: "4", nombre: "Luis", esJefatura: true }],
    }}));
    expect(html.match(/Jefatura/g)).toHaveLength(1);
    expect(html).toContain("Luis");
    expect(html).toContain("Carlos");
    expect(html).toContain("10/10/2026");
  });
});
