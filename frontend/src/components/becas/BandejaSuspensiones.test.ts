import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { BandejaSuspensiones, VACIO_BANDEJA } from "@/components/becas/BandejaSuspensiones";
import type { SuspensionVigentePrograma } from "@/lib/contratos/s4-gestion-estado";

const pedro: SuspensionVigentePrograma = {
  becaId: "beca-pedro",
  programaId: "p1",
  nombrePrograma: "Becas Arte",
  postulanteId: "x",
  nombreBecario: "Pedro Pérez",
  cedula: "V-10000002",
  suspensionId: "s1",
  motivo: "Constancia de matrícula pendiente",
  accionRequerida: "Entregar la constancia de matrícula",
  fechaRevision: "2026-11-15",
  indefinida: false,
  inicioUtc: "2026-10-01T13:00:00Z",
  revisionAlcanzada: true,
};

describe("bandeja de suspensiones (HU-21.3)", () => {
  it("HU-21.3 E1: muestra motivo, fecha y la señal de revisión pendiente, y abre la beca", () => {
    const html = renderToStaticMarkup(createElement(BandejaSuspensiones, { filas: [pedro] }));
    expect(html).toContain("Pedro Pérez");
    expect(html).toContain("Constancia de matrícula pendiente");
    expect(html).toContain("15 nov 2026");
    expect(html).toContain("Revisión pendiente");
    expect(html).toContain('href="/becas/beca-pedro"');
  });

  it("HU-21.3 E3: la indefinida dice «Sin fecha» e «Indefinida»", () => {
    const html = renderToStaticMarkup(
      createElement(BandejaSuspensiones, {
        filas: [{ ...pedro, fechaRevision: null, indefinida: true, revisionAlcanzada: false }],
      })
    );
    expect(html).toContain("Sin fecha");
    expect(html).toContain("Indefinida");
    expect(html).not.toContain("Revisión pendiente");
  });

  it("sin suspensiones muestra el estado vacío", () => {
    expect(renderToStaticMarkup(createElement(BandejaSuspensiones, { filas: [] }))).toContain(VACIO_BANDEJA);
  });
});
