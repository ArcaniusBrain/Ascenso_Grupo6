import { describe, expect, it } from "vitest";
import {
  distribuirNavegacion,
  esSeccionActiva,
  filtrarNavegacionPorRoles,
  marcaActivaMas,
  resolverDestinoCampana,
  SECCIONES_PLATAFORMA,
} from "@/lib/navegacion";

describe("sección activa de la navegación", () => {
  it("marca la sección y sus páginas internas", () => {
    expect(esSeccionActiva("/becas", "/becas")).toBe(true);
    expect(esSeccionActiva("/becas/b1/linea-tiempo", "/becas")).toBe(true);
    expect(esSeccionActiva("/convocatorias", "/convocatorias")).toBe(true);
    expect(esSeccionActiva("/postulaciones", "/postulaciones")).toBe(true);
    expect(esSeccionActiva("/postulaciones/perfil", "/postulaciones")).toBe(true);
    expect(esSeccionActiva("/postulaciones/post-123", "/postulaciones")).toBe(true);
  });

  it("no confunde prefijos parecidos ni marca Inicio en otras páginas", () => {
    expect(esSeccionActiva("/becas-antiguas", "/becas")).toBe(false);
    expect(esSeccionActiva("/postulaciones-archivo", "/postulaciones")).toBe(false);
    expect(esSeccionActiva("/inicio/algo", "/inicio")).toBe(false);
  });
});

describe("secciones de convocatorias y postulaciones por rol", () => {
  it("ubica postulaciones inmediatamente después de convocatorias en el orden global", () => {
    const idxConvocatorias = SECCIONES_PLATAFORMA.findIndex((s) => s.id === "convocatorias");
    const idxPostulaciones = SECCIONES_PLATAFORMA.findIndex((s) => s.id === "postulaciones");
    const idxBecas = SECCIONES_PLATAFORMA.findIndex((s) => s.id === "becas");
    expect(idxConvocatorias).toBeGreaterThan(0);
    expect(idxPostulaciones).toBe(idxConvocatorias + 1);
    expect(idxBecas).toBe(idxPostulaciones + 1);
  });

  it("muestra convocatorias y postulaciones a POSTULANTE y COORDINADOR, y solo convocatorias a DIRECCION y COMITE", () => {
    const idsPostulante = filtrarNavegacionPorRoles(["POSTULANTE"]).map((s) => s.id);
    const idsCoordinador = filtrarNavegacionPorRoles(["COORDINADOR"]).map((s) => s.id);
    const idsDireccion = filtrarNavegacionPorRoles(["DIRECCION"]).map((s) => s.id);
    const idsComite = filtrarNavegacionPorRoles(["COMITE"]).map((s) => s.id);

    expect(idsPostulante).toContain("convocatorias");
    expect(idsPostulante).toContain("postulaciones");
    expect(idsCoordinador).toContain("convocatorias");
    expect(idsCoordinador).toContain("postulaciones");
    expect(idsDireccion).toContain("convocatorias");
    expect(idsDireccion).not.toContain("postulaciones");
    expect(idsComite).toContain("convocatorias");
    expect(idsComite).not.toContain("postulaciones");
  });
});

describe("ítem «Más» de la barra", () => {
  it("con pocas secciones no hay «Más»", () => {
    const { lugares, masEnLg, masEnXl } = distribuirNavegacion(4);
    expect(masEnLg).toBe(false);
    expect(masEnXl).toBe(false);
    expect(lugares.every((l) => l.enMas === null)).toBe(true);
  });

  it("con 12 secciones (Dirección) se ven 4 en lg, 5 en xl, 7 desde 90 rem y el resto en «Más»", () => {
    const { lugares, masEnLg, masEnXl, masEnAncho } = distribuirNavegacion(12);
    expect(masEnLg && masEnXl && masEnAncho).toBe(true);
    expect(lugares.slice(0, 4).every((l) => l.enBarra === "flex")).toBe(true);
    expect(lugares[4]).toEqual({ enBarra: "hidden xl:flex", enMas: "xl:hidden" });
    expect(lugares[5]).toEqual({ enBarra: "hidden min-[90rem]:flex", enMas: "min-[90rem]:hidden" });
    expect(lugares[11]).toEqual({ enBarra: "hidden", enMas: "" });
  });

  it("«Más» se marca solo mientras la sección activa está dentro del desplegable", () => {
    expect(marcaActivaMas(2, 12).activa).toBe("");
    expect(marcaActivaMas(4, 12).activa).toBe("max-xl");
    expect(marcaActivaMas(5, 12).activa).toBe("max-min-[90rem]");
    expect(marcaActivaMas(9, 12).activa).toBe("siempre");
    expect(marcaActivaMas(-1, 12).activa).toBe("");
  });

  it("con 7 secciones «Más» solo aparece por debajo de 90 rem", () => {
    const { masEnLg, masEnXl, masEnAncho } = distribuirNavegacion(7);
    expect(masEnLg && masEnXl).toBe(true);
    expect(masEnAncho).toBe(false);
  });
});

describe("secciones de comunicaciones (RF-29, RF-30, RF-32)", () => {
  it("muestra Consultas a POSTULANTE, BECARIO y COORDINADOR, y Notificaciones solo a COORDINADOR", () => {
    expect(filtrarNavegacionPorRoles(["POSTULANTE"]).map((x) => x.id)).toContain("consultas");
    expect(filtrarNavegacionPorRoles(["POSTULANTE"]).map((x) => x.id)).not.toContain("notificaciones");

    expect(filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id)).toContain("consultas");
    expect(filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id)).not.toContain("notificaciones");

    const coord = filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id);
    expect(coord).toContain("consultas");
    expect(coord).toContain("notificaciones");

    for (const rol of ["DIRECCION", "FINANZAS", "ENLACE_UNIVERSIDAD", "ADMINISTRADOR"]) {
      const ids = filtrarNavegacionPorRoles([rol]).map((x) => x.id);
      expect(ids).not.toContain("consultas");
      expect(ids).not.toContain("notificaciones");
    }
  });

  it("resuelve el destino contextual del botón de campana según rol", () => {
    expect(resolverDestinoCampana(["COORDINADOR"])?.href).toBe("/notificaciones");
    expect(resolverDestinoCampana(["POSTULANTE"])?.href).toBe("/consultas");
    expect(resolverDestinoCampana(["BECARIO"])?.href).toBe("/consultas");
    expect(resolverDestinoCampana(["FINANZAS"])).toBeNull();
  });
});
