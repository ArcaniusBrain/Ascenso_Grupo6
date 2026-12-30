import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { perfilEvaluacion, type Caso } from "@/lib/evaluaciones";
import { BandejaEvaluacion } from "./BandejaEvaluacion";

const caso: Caso = {
  postulacionId: "postulacion", postulanteId: "persona", programaId: "programa", cicloId: "ciclo",
  periodo: "2026-2", carrera: "Ingeniería", version: 3, enEvaluacion: true,
  conflictoPropio: false, excepcion: false, aviso: "Pendiente de reasignación",
  evaluadores: [
    { usuarioId: "ana", nombre: "Ana", vigente: true, conflicto: false },
    { usuarioId: "luis", nombre: "Luis", vigente: false, conflicto: true },
    { usuarioId: "rosa", nombre: "Rosa", vigente: false, conflicto: false },
  ],
  historial: [{ id: "uno", usuarioId: "luis", retiradaEnUtc: "2026-12-01", reemplazaId: null }],
};
const pintar = (coordinador: boolean, inicial: Caso[]) =>
  renderToStaticMarkup(createElement(BandejaEvaluacion, { coordinador, inicial }));

describe("HU-06.2 y HU-39.1", () => {
  it("HU-39.1 E7 requiere permiso, rol y segundo factor", () => {
    const base = { roles: ["COMITE"], permisos: ["evaluaciones.puntuar"], segundoFactorVerificado: true };
    expect(perfilEvaluacion(base)).toBe("evaluador");
    expect(perfilEvaluacion({ ...base, roles: ["FINANZAS"] })).toBeNull();
    expect(perfilEvaluacion({ ...base, permisos: [] })).toBeNull();
    expect(perfilEvaluacion({ ...base, segundoFactorVerificado: false })).toBeNull();
  });
  it("HU-39.1 E4 E9 permite declarar antes de puntuar y retira el caso del evaluador", () => {
    const html = pintar(false, [caso]);
    expect(html).toContain("Declarar conflicto de interés");
    expect(html).not.toContain("Confirmar asignación");
    expect(html).not.toContain("Luis");
    expect(pintar(false, [])).not.toContain("Ingeniería");
  });
  it("HU-06.2 E7 E10 distingue vacíos y reasignaciones", () => {
    const html = pintar(true, [caso]);
    expect(html).toContain("Pendiente de reasignación");
    expect(html).toContain("Autorizo la excepción");
    expect(pintar(true, [])).toContain("No hay postulaciones en evaluación para asignar.");
    expect(pintar(true, [{ ...caso, conflictoPropio: true }])).not.toContain("Confirmar asignación");
  });
  it("HU-39.1 E6 HU-06.2 E11 informa al coordinador del reemplazo", () => {
    const html = pintar(true, [{ ...caso, aviso: null, historial: [
      ...caso.historial, { id: "dos", usuarioId: "rosa", retiradaEnUtc: null, reemplazaId: "uno" },
    ] }]);
    expect(html).toContain("Rosa reemplazó a Luis");
    expect(html).not.toContain("Pendiente de reasignación");
  });
});
