import { describe, expect, it, vi } from "vitest";
import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { ContenidoPanel } from "@/app/(app)/indicadores/PanelDireccion";
import { mostrar, puedeVerPanel, suscribir } from "./indicadores";

describe("HU-40.1", () => {
  it("distingue cero, sin ciclos y definición ausente", () => {
    expect(mostrar({ estado: "DISPONIBLE", valor: 0 })).toBe("0");
    expect(mostrar({ estado: "SIN_CICLOS", valor: null })).toContain("Sin ciclos");
    expect(mostrar({ estado: "DEFINICION_PENDIENTE", valor: null })).toContain("pendiente");
  });
  it("representa los cuatro indicadores sin sustituir datos ausentes por ceros", () => {
    const pendiente = { estado: "DEFINICION_PENDIENTE", valor: null };
    const html = renderToStaticMarkup(createElement(ContenidoPanel, { error: "", panel: {
      actualizadoEnUtc: null, consultadoEnUtc: "2026-12-30T00:00:00Z", ciclos: [],
      indicadores: { postulantesActivos: pendiente, tasaAprobacion: pendiente, becariosEnRiesgo: pendiente,
        presupuestos: [{ programaId: "Programa A", moneda: "USD", ejecutado: 0, disponible: null, estado: "SIN_APORTES" }] }
    } }));
    expect(html).toContain("0,00 USD");
    expect(html).toContain("Sin datos");
    expect(html.match(/Definición pendiente/g)).toHaveLength(3);
  });
  it("distingue carga y error", () => {
    const render = (error: string) => renderToStaticMarkup(createElement(ContenidoPanel, { error, panel: null }));
    expect(render("")).toContain("Cargando");
    expect(render("Falló")).toContain("alert");
  });
  it("exige Dirección, MFA y permiso", () => {
    const s = { roles: ["DIRECCION"], segundoFactorVerificado: true, permisos: ["reportes.institucional"] };
    expect(puedeVerPanel(s)).toBe(true);
    expect(puedeVerPanel({ ...s, roles: ["COORDINADOR"] })).toBe(false);
    expect(puedeVerPanel({ ...s, segundoFactorVerificado: false })).toBe(false);
    expect(puedeVerPanel({ ...s, permisos: [] })).toBe(false);
  });
  it("recupera la instantánea al conectar, recibir eventos y reconectar, y libera recursos", async () => {
    const hub = { on: vi.fn(), off: vi.fn(), onreconnected: vi.fn(), onreconnecting: vi.fn(),
      onclose: vi.fn(), start: vi.fn(async () => {}), stop: vi.fn(async () => {}) };
    const leer = vi.fn();
    const salir = suscribir(hub, leer, vi.fn());
    await Promise.resolve();
    hub.on.mock.calls[0][1]();
    hub.onreconnected.mock.calls[0][0]();
    expect(leer).toHaveBeenCalledTimes(3);
    salir();
    hub.onreconnected.mock.calls[0][0]();
    expect(leer).toHaveBeenCalledTimes(3);
    expect(hub.stop).toHaveBeenCalledOnce();
    expect(hub.off).toHaveBeenCalledWith("IndicadoresActualizados", leer);
  });
});
