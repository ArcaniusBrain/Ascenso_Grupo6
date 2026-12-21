import { describe, expect, it } from "vitest";
import { formatearMoneda } from "@/lib/formato";
import type { EstadoFinancieroDto } from "@/lib/contratos/s6-fondos-auditoria";
import {
  construirSolicitudExportacion,
  filasBecasPorEstado,
  filasComprometido,
  interpretarConsulta,
  puedeExportar,
  rutaExportacionesFinancieras,
  terminosEcuacion,
} from "@/lib/fondos-auditoria/estadoFinanciero";

function estado(parcial: Partial<EstadoFinancieroDto> = {}): EstadoFinancieroDto {
  return {
    snapshotId: "snap-1",
    programaId: "p-ing",
    moneda: "USD",
    presupuestoTotal: 100000,
    comprometido: 30000,
    comprometidoBecas: 20000,
    comprometidoOfertasPendientes: 6000,
    comprometidoRenovacionesPendientes: 4000,
    desembolsado: 40000,
    disponible: 30000,
    desgloseBecas: {
      activas: 10,
      suspendidas: 1,
      inactivas: 2,
      revocadas: 1,
      ofertasPendientesCantidad: 3,
      renovacionesPendientesCantidad: 1,
    },
    sinMovimientos: false,
    calculadoEnUtc: "2026-12-20T14:00:00Z",
    ...parcial,
  };
}

describe("HU-23.1 Escenario 1: cuatro cifras y desglose", () => {
  it("muestra presupuesto total, comprometido, desembolsado y disponible tal como los da S6", () => {
    const terminos = terminosEcuacion(estado());
    expect(terminos.map((t) => [t.etiqueta, t.valor])).toEqual([
      ["Presupuesto total", formatearMoneda(100000, "USD")],
      ["Comprometido", formatearMoneda(30000, "USD")],
      ["Desembolsado", formatearMoneda(40000, "USD")],
      ["Disponible", formatearMoneda(30000, "USD")],
    ]);
    expect(terminos.filter((t) => t.resultado).map((t) => t.id)).toEqual(["disponible"]);
  });

  it("no corrige cifras: un disponible recortado por S6 se muestra tal cual", () => {
    const terminos = terminosEcuacion(estado({ presupuestoTotal: 10, comprometido: 20, desembolsado: 0, disponible: 0 }));
    expect(terminos.at(-1)?.valor).toBe(formatearMoneda(0, "USD"));
  });

  it("desglosa lo comprometido en becas, ofertas pendientes y renovaciones pendientes", () => {
    expect(filasComprometido(estado()).map((f) => [f.etiqueta, f.valor])).toEqual([
      ["Becas otorgadas sin desembolsar", formatearMoneda(20000, "USD")],
      ["Ofertas pendientes", `${formatearMoneda(6000, "USD")} · 3 ofertas`],
      ["Renovaciones pendientes", `${formatearMoneda(4000, "USD")} · 1 renovación`],
    ]);
  });

  it("cuenta las becas por estado", () => {
    expect(filasBecasPorEstado(estado()).map((f) => [f.etiqueta, f.valor])).toEqual([
      ["Activas", "10"],
      ["Suspendidas", "1"],
      ["Inactivas", "2"],
      ["Revocadas", "1"],
    ]);
  });
});

describe("HU-23.1 FA-1: programa sin becas", () => {
  it("muestra comprometido y desembolsado en cero y el disponible igual al presupuesto, como llegan", () => {
    const sinBecas = estado({
      comprometido: 0,
      comprometidoBecas: 0,
      comprometidoOfertasPendientes: 0,
      comprometidoRenovacionesPendientes: 0,
      desembolsado: 0,
      disponible: 100000,
      sinMovimientos: true,
      desgloseBecas: { activas: 0, suspendidas: 0, inactivas: 0, revocadas: 0, ofertasPendientesCantidad: 0, renovacionesPendientesCantidad: 0 },
    });

    const valores = Object.fromEntries(terminosEcuacion(sinBecas).map((t) => [t.id, t.valor]));
    expect(valores).toEqual({
      total: formatearMoneda(100000, "USD"),
      comprometido: formatearMoneda(0, "USD"),
      desembolsado: formatearMoneda(0, "USD"),
      disponible: formatearMoneda(100000, "USD"),
    });
    expect(interpretarConsulta("p-salud", { ok: true, datos: sinBecas })).toEqual({ tipo: "cifras", estado: sinBecas });
  });
});

describe("HU-23.1 Escenario 5: la exportación usa la instantánea de la pantalla", () => {
  it("el POST lleva el snapshotId mostrado y el formato elegido", () => {
    expect(construirSolicitudExportacion(estado({ snapshotId: "snap-40000" }), "JSON")).toEqual({
      snapshotId: "snap-40000",
      formato: "JSON",
    });
    expect(rutaExportacionesFinancieras("p-ing")).toBe("/api/v1/reportes/financiero/programas/p-ing/exportaciones");
  });

  it("sin cifras en pantalla no se arma ninguna solicitud", () => {
    expect(construirSolicitudExportacion(null, "CSV")).toBeNull();
    expect(construirSolicitudExportacion(estado({ snapshotId: "" }), "CSV")).toBeNull();
  });
});

describe("HU-23.1 FA-4: acceso denegado", () => {
  it("un 403 se muestra como acceso denegado, sin cifras ni «Exportar»", () => {
    const resultado = interpretarConsulta("p-ing", {
      ok: false,
      status: 403,
      mensaje: "Solo el personal financiero o de Dirección puede consultar o exportar el estado financiero.",
    });
    expect(resultado).toEqual({
      tipo: "accesoDenegado",
      mensaje: "Solo el personal financiero o de Dirección puede consultar o exportar el estado financiero.",
    });
    expect(puedeExportar(resultado)).toBe(false);
  });

  it("otro error muestra el detalle de S6 tal cual y tampoco exporta", () => {
    const resultado = interpretarConsulta("p-ing", { ok: false, status: 503, mensaje: "Lectura no disponible." });
    expect(resultado).toEqual({ tipo: "error", mensaje: "Lectura no disponible." });
    expect(puedeExportar(resultado)).toBe(false);
  });

  it("sin programa elegido no se consulta ni se exporta", () => {
    expect(interpretarConsulta(null, null)).toEqual({ tipo: "sinPrograma" });
    expect(puedeExportar({ tipo: "sinPrograma" })).toBe(false);
  });
});
