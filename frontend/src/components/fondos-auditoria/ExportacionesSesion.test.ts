import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { EcuacionFondos } from "@/components/fondos-auditoria/EcuacionFondos";
import { ExportacionesSesion } from "@/components/fondos-auditoria/ExportacionesSesion";
import type { EstadoExportacion } from "@/lib/contratos/s6-fondos-auditoria";
import type { FilaExportacion } from "@/lib/fondos-auditoria/exportaciones";

const MENSAJES: Record<EstadoExportacion, string> = {
  PREPARANDO: "La exportación se está generando.",
  LISTO: "La exportación de auditoría está lista para descarga.",
  FALLIDO: "No se pudo generar la exportación. Intenta de nuevo.",
};

function fila(estado: EstadoExportacion): FilaExportacion {
  return {
    entrada: {
      familia: "auditoria",
      exportacionId: `e-${estado}`,
      usuarioId: "u-1",
      programaId: null,
      tipo: "USO_FONDOS",
      formato: "CSV",
      solicitadoEnUtc: "2026-12-20T14:00:00Z",
    },
    vista: {
      id: `e-${estado}`,
      familia: "auditoria",
      estado,
      mensaje: MENSAJES[estado],
      rutaArchivo: estado === "LISTO" ? "/api/v1/reportes/auditoria/exportaciones/e-LISTO/archivo" : null,
      nombreArchivo: null,
      programaId: null,
      tipo: "USO_FONDOS",
      formato: "CSV",
      solicitadoEnUtc: "2026-12-20T14:00:00Z",
    },
    error: null,
  };
}

function pintar(filas: FilaExportacion[]) {
  return renderToStaticMarkup(
    createElement(ExportacionesSesion, { filas, vacio: "Todavía no pediste exportaciones en esta sesión.", descargando: null, onDescargar: () => {} })
  );
}

describe("ExportacionesSesion", () => {
  it("HU-36.1 Escenario 9: en curso muestra el mensaje de S6 y no ofrece descarga", () => {
    const html = pintar([fila("PREPARANDO")]);
    expect(html).toContain("La exportación se está generando.");
    expect(html).toContain('aria-live="polite"');
    expect(html).not.toContain("Descargar");
  });

  it("lista: ofrece «Descargar» como botón secundario", () => {
    const html = pintar([fila("LISTO")]);
    expect(html).toContain("La exportación de auditoría está lista para descarga.");
    expect(html).toContain("Descargar");
  });

  it("HU-36.1 Escenario 3: fallida sin archivo y con el mensaje tal cual", () => {
    const html = pintar([fila("FALLIDO")]);
    expect(html).toContain("No se pudo generar la exportación. Intenta de nuevo.");
    expect(html).not.toContain("Descargar");
  });

  it("sin exportaciones muestra el texto vacío", () => {
    expect(pintar([])).toContain("Todavía no pediste exportaciones en esta sesión.");
  });
});

describe("EcuacionFondos", () => {
  it("los signos son decorativos y el resultado va después del igual", () => {
    const html = renderToStaticMarkup(
      createElement(EcuacionFondos, {
        terminos: [
          { id: "total", etiqueta: "Presupuesto total", valor: "$ 100.000", resultado: false },
          { id: "comprometido", etiqueta: "Comprometido", valor: "$ 30.000", resultado: false },
          { id: "desembolsado", etiqueta: "Desembolsado", valor: "$ 40.000", resultado: false },
          { id: "disponible", etiqueta: "Disponible", valor: "$ 30.000", resultado: true },
        ],
      })
    );
    expect(html.match(/aria-hidden="true"[^>]*>−</g)).toHaveLength(2);
    expect(html.match(/aria-hidden="true"[^>]*>=</g)).toHaveLength(1);
    expect(html.search(/aria-hidden="true"[^>]*>=</)).toBeLessThan(html.indexOf("Disponible"));
  });
});
