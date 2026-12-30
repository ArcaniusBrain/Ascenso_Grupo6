import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { Puntuaciones, PeriodosEvaluacion } from "./Puntuaciones";

const rubrica = { id: "r", version: 4, criterios: [{ id: "c", nombre: "Ensayo", minimo: 0, maximo: 10, peso: 100 }] };
const ajenas = [{ version: 2, enviadaUtc: "2026-01-01", observaciones: null,
  puntuaciones: [{ criterioId: "c", puntos: 7.75, comentario: "Privado" }] }];
const pintar = (cerrado: boolean) => renderToStaticMarkup(createElement(Puntuaciones, {
  id: "p", inicial: { rubrica, cerrado, cierreRevision: "2026-12-31", propia: null, ajenas }
}));

describe("RF-07 y RF-08", () => {
  it("distingue ambos cierres", () => {
    const html = renderToStaticMarkup(createElement(PeriodosEvaluacion, { inicial: [{
      cicloId: "c", programaId: "p", periodo: "2026-2", version: 1, fechaCierre: "2026-10-31",
      cierreRevision: "2026-12-31", rubrica
    }] }));
    expect(html).toContain("2026-10-31");
    expect(html).toContain("2026-12-31");
    expect(html).not.toContain("Abrir evaluación");
  });
  it("muestra los límites y protege notas ajenas", () => {
    const html = pintar(false);
    for (const texto of ["Ensayo", "Guardar borrador", "Enviar evaluación", 'min="0"', 'max="10"', "Comentario"])
      expect(html).toContain(texto);
    expect(html).not.toContain("7.75");
  });
  it("muestra solo puntos enviados tras el cierre y desactiva la edición", () => {
    expect(pintar(true)).toContain("7.75");
    expect(pintar(true)).not.toContain("Privado");
    expect(pintar(true)).not.toContain("Guardar borrador");
  });
});