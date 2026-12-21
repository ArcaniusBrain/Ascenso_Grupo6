import { describe, expect, it } from "vitest";
import {
  SIN_PROGRAMAS,
  consultaHistorial,
  criterioListaBecas,
  fraseResumen,
  textoPeriodo,
  tonoEstadoBeca,
  tonoFranjaBeca,
  unaFilaPorBeca,
} from "@/lib/becas/presentacion";
import { entradasVisibles, navegacionTitular, pestanaActiva, pestanasVisibles, primerAviso } from "@/lib/becas/pestanas";

describe("lista de becas según el rol (HU-18.1)", () => {
  it("el becario ve sus becas por su cédula", () => {
    const criterio = criterioListaBecas(["BECARIO"], { cedula: "V-12345678" });
    expect(criterio).toEqual({ tipo: "cedula", cedula: "V-12345678" });
    expect(consultaHistorial(criterio)).toBe("?cedula=V-12345678");
  });

  it("el postulante va a sus ofertas: S4 solo da el historial por cédula al BECARIO", () => {
    expect(criterioListaBecas(["POSTULANTE"], { cedula: "V-1" })).toEqual({ tipo: "redirigir", ruta: "/ofertas" });
    expect(criterioListaBecas(["POSTULANTE", "BECARIO"], { cedula: "V-1" }).tipo).toBe("cedula");
  });

  it("la coordinadora ve solo un programa asignado y no puede pedir otro", () => {
    expect(criterioListaBecas(["COORDINADOR"], { programasAsignados: ["p1", "p2"] }, "p2")).toEqual({
      tipo: "programa",
      programaId: "p2",
    });
    expect(criterioListaBecas(["COORDINADOR"], { programasAsignados: ["p1"] }, "ajeno")).toEqual({
      tipo: "programa",
      programaId: "p1",
    });
  });

  it("una coordinadora sin programas asignados no ve becas", () => {
    expect(criterioListaBecas(["COORDINADOR"], { programasAsignados: [] })).toEqual({
      tipo: "sinAcceso",
      mensaje: SIN_PROGRAMAS,
    });
  });

  it("Dirección elige el programa y Finanzas va a su bandeja", () => {
    expect(criterioListaBecas(["DIRECCION"], {}).tipo).toBe("elegirPrograma");
    expect(consultaHistorial(criterioListaBecas(["DIRECCION"], {}, "p9"))).toBe("?programaId=p9");
    expect(criterioListaBecas(["FINANZAS"], {})).toEqual({ tipo: "redirigir", ruta: "/desembolsos" });
  });
});

describe("presentación de la beca", () => {
  const beca = {
    becaId: "b1",
    programaId: "p1",
    nombrePrograma: "Becas Ingeniería",
    universidadId: null,
    postulanteId: "x",
    nombreTitular: "María Rodríguez",
    codigoPeriodo: "2026-2",
    estado: "Activa",
    montoAprobado: 2000,
    montoRecibido: 1500,
    moneda: "USD",
  };

  it("la franja dice cuánto recibió del monto aprobado (Figma 09)", () => {
    const frase = fraseResumen(beca, true);
    expect(frase.startsWith("Becas Ingeniería, periodo 2026-2. Recibiste $ 1")).toBe(true);
    expect(frase).toContain("de $ 2");
    expect(fraseResumen(beca, false)).toContain("Recibió");
  });

  it("el color del estado sube con el avance y ámbar o rojo solo avisan", () => {
    expect(tonoEstadoBeca("Activa")).toBe("exito");
    expect(tonoEstadoBeca("SUSPENDIDA")).toBe("alerta");
    expect(tonoEstadoBeca("Revocada")).toBe("peligro");
    expect(tonoEstadoBeca("Inactiva")).toBe("neutro");
  });
});

describe("secciones y pestañas de «Mi beca»", () => {
  const entradas = [
    { id: "pausa", pestana: "mi-beca" as const, orden: 30, roles: ["BECARIO", "COORDINADOR"] },
    { id: "resumen", pestana: "mi-beca" as const, orden: 10, roles: ["BECARIO", "COORDINADOR", "DIRECCION"] },
    { id: "datos", pestana: "datos-pago" as const, orden: 10, roles: ["BECARIO"] },
  ];

  it("cada rol ve solo sus secciones, en orden", () => {
    expect(entradasVisibles(entradas, ["becario"]).map((e) => e.id)).toEqual(["resumen", "pausa", "datos"]);
    expect(entradasVisibles(entradas, ["DIRECCION"]).map((e) => e.id)).toEqual(["resumen"]);
  });

  it("solo aparecen las pestañas con contenido y se respeta la pedida si es visible", () => {
    const visibles = pestanasVisibles(entradasVisibles(entradas, ["BECARIO"]));
    expect(visibles.map((p) => p.id)).toEqual(["mi-beca", "datos-pago"]);
    expect(pestanaActiva("datos-pago", visibles)).toBe("datos-pago");
    expect(pestanaActiva("renovacion", visibles)).toBe("mi-beca");
    expect(pestanaActiva(undefined, [])).toBeNull();
  });

  it("muestra un solo aviso: el primero con contenido", () => {
    expect(primerAviso([null, "renovación", "otro"])).toBe("renovación");
    expect(primerAviso([null, undefined])).toBeNull();
  });
});

describe("periodos de la beca", () => {
  const beca = { codigoPeriodo: "2027-1", periodos: ["2026-2", "2027-1"] };

  it("muestra el periodo actual si la beca lo cubre y, si no, el rango", () => {
    expect(textoPeriodo(beca, "2026-2")).toBe("periodo 2026-2");
    expect(textoPeriodo(beca, null)).toBe("periodos 2026-2 a 2027-1");
    expect(textoPeriodo(beca, "2028-1")).toBe("periodos 2026-2 a 2027-1");
    expect(textoPeriodo({ codigoPeriodo: "2026-2" }, null)).toBe("periodo 2026-2");
  });

  it("la lista muestra una fila por beca, la del periodo actual si la tiene", () => {
    const filas = [
      { becaId: "b1", periodo: "2027-1" },
      { becaId: "b1", periodo: "2026-2" },
      { becaId: "b2", periodo: "2025-2" },
    ];
    expect(unaFilaPorBeca(filas, "2026-2")).toEqual([
      { becaId: "b1", periodo: "2026-2" },
      { becaId: "b2", periodo: "2025-2" },
    ]);
    expect(unaFilaPorBeca(filas, null).map((f) => f.periodo)).toEqual(["2027-1", "2025-2"]);
  });
});

describe("color de la franja de una beca", () => {
  it("verde si está lograda, turquesa si se otorga y azul si está suspendida", () => {
    expect(tonoFranjaBeca("Activa")).toBe("logrado");
    expect(tonoFranjaBeca("Otorgada")).toBe("proceso");
    expect(tonoFranjaBeca("Suspendida")).toBe("inicio");
  });
});

describe("barra del titular dentro de su beca", () => {
  it("muestra las pestañas visibles de la beca con la activa marcada", () => {
    const entradas = [
      { id: "resumen", pestana: "mi-beca" as const, orden: 10, roles: ["BECARIO"] },
      { id: "datos", pestana: "datos-pago" as const, orden: 10, roles: ["BECARIO"] },
    ];
    expect(navegacionTitular("b1", entradas, ["BECARIO"], "mi-beca")).toEqual([
      { id: "mi-beca", etiqueta: "Mi beca", href: "/becas/b1?pestana=mi-beca", activo: true },
      { id: "datos-pago", etiqueta: "Datos de pago", href: "/becas/b1?pestana=datos-pago", activo: false },
    ]);
  });
});
