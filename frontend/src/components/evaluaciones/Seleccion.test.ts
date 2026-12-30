import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { Seleccion, type Vista } from "./Seleccion";

const inicial: Vista = { ranking: { cupo: 1, insuficiente: true, filas: [] }, pendientes: {}, revision: "1",
  seleccionados: [], espera: [], puedeConfirmarEspera: true };
const pintar = (vista: Vista) => renderToStaticMarkup(createElement(Seleccion, { ciclo: "c", coordinador: true, inicial: vista }));

it("HU-09.2 y HU-10.2 muestran los vacíos del ciclo", () => {
  expect(pintar(inicial)).toContain("No hay postulaciones con puntuación consolidada");
  expect(pintar(inicial)).toContain("No hay postulantes en lista de espera");
});
it("señala empates y presupuesto sin elegir automáticamente", () => {
  const html = pintar({ ...inicial, ranking: { cupo: 1, insuficiente: true, filas: ["A", "B"].map((id, i) =>
    ({ id, puesto: i + 1, total: 90, discrepancia: true, dentro: false, empate: true })) } });
  expect(html).toContain("Empate en el corte");
  expect(html).toContain("Presupuesto insuficiente");
  expect(html).toContain("Diferencia grande");
  expect(html).not.toContain("checked");
  expect(html.indexOf("1. A")).toBeLessThan(html.indexOf("2. B"));
});