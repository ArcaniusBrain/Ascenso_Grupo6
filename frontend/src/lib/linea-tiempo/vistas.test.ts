import { readdirSync, readFileSync } from "node:fs";
import path from "node:path";
import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { DetalleEvento } from "@/components/linea-tiempo/DetalleEvento";
import { ListaEventos } from "@/components/linea-tiempo/ListaEventos";
import { entradasVisibles } from "@/lib/becas/pestanas";
import { SECCIONES_BECA } from "@/lib/becas/secciones";
import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";
import { hrefEvento } from "@/lib/linea-tiempo/consulta";

const SRC = path.resolve(__dirname, "../..");

describe("sección «Línea de tiempo» de «Mi beca» (design D1 y D8)", () => {
  const ids = (roles: string[]) => entradasVisibles(SECCIONES_BECA, roles).map((e) => e.id);

  it("la ven el becario titular y el coordinador del programa", () => {
    expect(ids(["BECARIO"])).toContain("linea-tiempo");
    expect(ids(["COORDINADOR"])).toContain("linea-tiempo");
  });

  it("no se declara para Dirección ni Finanzas (S6 les responde 403)", () => {
    expect(ids(["DIRECCION"])).not.toContain("linea-tiempo");
    expect(ids(["FINANZAS"])).not.toContain("linea-tiempo");
  });

  it("va en la pestaña «Mi beca» después de los datos de la beca", () => {
    const entrada = SECCIONES_BECA.find((e) => e.id === "linea-tiempo");
    expect(entrada?.pestana).toBe("mi-beca");
    expect(ids(["BECARIO"]).indexOf("linea-tiempo")).toBeGreaterThan(ids(["BECARIO"]).indexOf("resumen"));
  });

  it("va en la columna lateral de 360 de Figma 09 (nodo 26:768)", () => {
    expect(SECCIONES_BECA.find((e) => e.id === "linea-tiempo")?.columna).toBe("lateral");
  });
});

describe("lista de eventos", () => {
  const eventos: EventoLineaTiempoDto[] = [
    { eventoId: "e1", ocurridoEn: "2026-08-02T09:00:00-04:00", tipo: "OFERTA_ACEPTADA", etiqueta: "Otorgamiento", categoria: "OTORGAMIENTO", detalle: {} },
    {
      eventoId: "e2",
      ocurridoEn: "2026-11-15T10:32:00-04:00",
      tipo: "PAGO_CONFIRMADO",
      etiqueta: "Desembolso confirmado",
      categoria: "DESEMBOLSO",
      detalle: { monto: "500", moneda: "USD" },
    },
  ];

  it("pinta una lista ordenada con cada fila como enlace a su detalle y su nombre accesible completo", () => {
    const html = renderToStaticMarkup(
      createElement(ListaEventos, { eventos, hrefEvento: (e: EventoLineaTiempoDto) => hrefEvento("b1", e.eventoId) })
    );
    expect(html).toContain("<ol");
    expect(html.indexOf("Otorgamiento")).toBeLessThan(html.indexOf("Desembolso confirmado, $ 500"));
    expect(html).toContain('href="/becas/b1/linea-tiempo/e2"');
    expect(html).toContain('aria-label="Desembolso confirmado, $ 500, 15 nov 2026. Ver detalle"');
    expect(html).toContain("15 nov 2026");
    expect(html).not.toMatch(/\d+px/);
  });
});

describe("detalle del evento", () => {
  const pintar = (evento: EventoLineaTiempoDto) => renderToStaticMarkup(createElement(DetalleEvento, { evento }));

  it("Escenario 9: el paso a Inactiva muestra su fecha y su motivo", () => {
    const html = pintar({
      eventoId: "e9",
      ocurridoEn: "2027-01-10T00:05:00-04:00",
      tipo: "INACTIVACION",
      etiqueta: "Paso a Inactiva",
      categoria: "INACTIVACION",
      estadoNuevo: "Inactiva",
      estadoAnterior: "Activa",
      justificacion: "Cierre de la ventana de renovación",
      actorRol: "Sistema",
      detalle: { motivo: "RENOVACION_RECHAZADA" },
    });
    expect(html).toContain("10 ene 2027, 00:05");
    expect(html).toContain("Beca no renovada: renovación rechazada");
    expect(html).toContain("Estado anterior de la beca");
    expect(html).toContain("Registrado por");
    expect(html).not.toMatch(/<button/);
  });

  it("Motivo de la suspensión para el becario: sin estado anterior ni quién registró", () => {
    const html = pintar({
      eventoId: "e7",
      ocurridoEn: "2026-11-20T09:00:00-04:00",
      tipo: "SUSPENSION",
      etiqueta: "Suspensión",
      categoria: "SUSPENSION",
      estadoNuevo: "Suspendida",
      justificacion: "No entregó el reporte académico del periodo 2026-2.",
      detalle: { accionRequerida: "Entregar el reporte", indefinida: "false" },
    });
    expect(html).toContain(">Motivo<");
    expect(html).toContain("No entregó el reporte académico del periodo 2026-2.");
    expect(html).not.toContain("Estado anterior");
    expect(html).not.toContain("Registrado por");
  });
});

describe("Escenario 3: eventos no editables", () => {
  it("ningún componente de la línea de tiempo ofrece editar ni eliminar un evento", () => {
    const carpetas = ["components/linea-tiempo", "app/(app)/becas/[id]/linea-tiempo"];
    const archivos = [
      path.join(SRC, "components/becas/secciones/LineaTiempo.tsx"),
      ...carpetas.flatMap((c) => listar(path.join(SRC, c))),
    ];
    expect(archivos.length).toBeGreaterThan(3);
    for (const archivo of archivos) {
      // Se revisa el código, no los comentarios que explican que la vista es de solo lectura.
      const codigo = readFileSync(archivo, "utf-8")
        .replace(/\/\*[\s\S]*?\*\//g, "")
        .replace(/^\s*\/\/.*$/gm, "");
      expect(codigo, archivo).not.toMatch(/editar|eliminar|borrar|modificar|onClick|method:\s*["'](POST|PUT|PATCH|DELETE)/i);
    }
  });
});

function listar(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
    e.isDirectory() ? listar(path.join(dir, e.name)) : /\.tsx?$/.test(e.name) ? [path.join(dir, e.name)] : []
  );
}
