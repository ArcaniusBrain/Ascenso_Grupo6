import { describe, expect, it } from "vitest";
import {
  columnasPorModo,
  consultaCriterio,
  criterioDesdeParams,
  encabezadoPersona,
  marcaAlcance,
  mensajeSinResultados,
  puedeAbrirBeca,
  puedeUsarHistorial,
  quitarFiltro,
  RUTA_HISTORIAL,
} from "@/lib/historial-becas/busqueda";
import { esSeccionActiva, filtrarNavegacionPorRoles } from "@/lib/navegacion";

describe("Búsqueda del historial de becas desde la plataforma", () => {
  it("Becas de una persona con señal de beca activa: columnas de la beca, marca y encabezado de la persona", () => {
    const criterio = criterioDesdeParams({ cedula: " V-12345678 " });
    expect(criterio).toEqual({ modo: "cedula", valor: "V-12345678" });
    expect(consultaCriterio(criterio!)).toBe("?cedula=V-12345678");
    expect(columnasPorModo("cedula")).toEqual(["programa", "periodo", "monto", "marca", "estado", "activa"]);
    expect(marcaAlcance("Completo")).toBe("Completo");
    expect(marcaAlcance("Parcial")).toBe("Parcial");
    expect(encabezadoPersona([{ nombrePostulante: "María Gómez", cedulaPostulante: "V-12345678" }])).toBe(
      "María Gómez · V-12345678"
    );
    expect(encabezadoPersona([])).toBeNull();
  });

  it("Búsqueda por programa y por un periodo anterior: un solo criterio y la persona en las columnas", () => {
    expect(consultaCriterio(criterioDesdeParams({ programaId: "prog-1" })!)).toBe("?programaId=prog-1");
    expect(consultaCriterio(criterioDesdeParams({ periodo: "2026-1" })!)).toBe("?periodo=2026-1");
    // Con varios parámetros manda uno solo.
    expect(criterioDesdeParams({ cedula: "V-1", periodo: "2026-1" })).toEqual({ modo: "cedula", valor: "V-1" });
    expect(columnasPorModo("programa")).toEqual(["persona", "programa", "periodo", "estado"]);
    expect(columnasPorModo("periodo")).toContain("persona");
    expect(criterioDesdeParams({})).toBeNull();
  });

  it("«Quitar filtro» vuelve a la búsqueda por cédula sin resultados", () => {
    expect(quitarFiltro()).toEqual({ modo: "cedula", valor: "", ruta: "/historial-becas" });
  });

  it("Un becario no usa la búsqueda: no está en su navegación ni en la del postulante", () => {
    expect(puedeUsarHistorial(["BECARIO"])).toBe(false);
    expect(puedeUsarHistorial(["POSTULANTE"])).toBe(false);
    expect(puedeUsarHistorial(["FINANZAS"])).toBe(false);
    expect(puedeUsarHistorial(["COORDINADOR"])).toBe(true);
    expect(puedeUsarHistorial(["DIRECCION"])).toBe(true);
    expect(filtrarNavegacionPorRoles(["BECARIO"]).map((x) => x.id)).not.toContain("historial-becas");
    expect(filtrarNavegacionPorRoles(["POSTULANTE"]).map((x) => x.id)).not.toContain("historial-becas");
    expect(filtrarNavegacionPorRoles(["DIRECCION"]).map((x) => x.id)).toContain("historial-becas");
  });

  it("En el historial la barra marca solo «Historial», no también «Becas» (design D9)", () => {
    const activas = filtrarNavegacionPorRoles(["DIRECCION"]).filter((x) => esSeccionActiva(RUTA_HISTORIAL, x.href));
    expect(activas.map((x) => x.id)).toEqual(["historial-becas"]);
  });

  it("Abrir la beca desde el historial: Dirección siempre; la coordinación solo en sus programas", () => {
    expect(puedeAbrirBeca({ programaId: "p1" }, { roles: ["DIRECCION"] })).toBe(true);
    expect(puedeAbrirBeca({ programaId: "p1" }, { roles: ["COORDINADOR"], programasAsignados: ["p1"] })).toBe(true);
    expect(puedeAbrirBeca({ programaId: "p2" }, { roles: ["COORDINADOR"], programasAsignados: ["p1"] })).toBe(false);
  });

  it("Mensajes sin resultados: el mensaje o el detalle del sistema, tal cual", () => {
    const vacios = [
      "María Gómez no tiene becas registradas.",
      "No hay becas para el periodo 2025-1.",
      "No hay becas en el programa Becas Música.",
    ];
    for (const mensaje of vacios) {
      expect(mensajeSinResultados({ ok: true, datos: { items: [], mensaje } })).toEqual({ texto: mensaje, tono: "info" });
    }
    expect(
      mensajeSinResultados({ ok: false, mensaje: "No se encontró a una persona con la identificación V-12345678." })
    ).toEqual({ texto: "No se encontró a una persona con la identificación V-12345678.", tono: "peligro" });
    expect(mensajeSinResultados({ ok: true, datos: { items: [{}], mensaje: null } })).toBeNull();
  });
});
