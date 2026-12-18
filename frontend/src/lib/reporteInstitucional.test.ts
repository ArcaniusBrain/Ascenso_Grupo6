import { describe, expect, it, vi } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import { resolverDestinoBackend } from "@/lib/bff/router";
import { filtrarNavegacionPorRoles } from "@/lib/navegacion";
import type { ConfiguracionBff } from "@/lib/config/env";
import type { ReporteInstitucionalDto } from "@/lib/contratos/s6";
import {
  MENSAJE_SIN_DESGLOSE_MONETARIO,
  construirSolicitud,
  esperarReporte,
  interpretarError,
  mensajeVisible,
  opcionesDeValor,
  tarjetasCifras,
  type UniversidadConCarreras,
} from "@/lib/reporteInstitucional";

const UNIVERSIDADES: UniversidadConCarreras[] = [
  { id: "u-ucab", nombre: "UCAB", carreras: ["Ingeniería Civil", "Derecho"] },
  { id: "u-otra", nombre: "Universidad Aliada", carreras: ["derecho", "Arquitectura"] },
];

function reporte(parcial: Partial<ReporteInstitucionalDto>): ReporteInstitucionalDto {
  return {
    solicitudId: "s-1",
    estado: "LISTO",
    mensaje: null,
    desglose: "NINGUNO",
    valorDesglose: null,
    solicitadoEnUtc: "2026-12-17T15:00:00Z",
    completadoEnUtc: "2026-12-17T15:00:01Z",
    cifras: null,
    ...parcial,
  };
}

describe("Reporte consolidado institucional (RF-34 · HU-34.1)", () => {
  it("Escenario 7: solo Dirección ve la sección en la navegación", () => {
    expect(filtrarNavegacionPorRoles(["DIRECCION"]).map((x) => x.id)).toContain("reporte-institucional");
    expect(filtrarNavegacionPorRoles(["COORDINADOR"]).map((x) => x.id)).not.toContain("reporte-institucional");
    expect(filtrarNavegacionPorRoles(["FINANZAS"]).map((x) => x.id)).not.toContain("reporte-institucional");
  });

  it("Escenario 7: un 403 de S6 es acceso denegado sin cifras", () => {
    const error = interpretarError(
      new ErrorApiAscenso({ status: 403, detail: "Solo Dirección puede abrir el reporte consolidado institucional." })
    );
    expect(error).toEqual({ accesoDenegado: true, mensaje: "Solo Dirección puede abrir el reporte consolidado institucional." });
  });

  it("el BFF envía las rutas del reporte a S6", () => {
    const config: ConfiguracionBff = {
      sessionSecret: "secreto-prueba-ascenso-2026-con-mas-de-treinta-y-dos-bytes",
      gatewayUrl: null,
      esProduccion: false,
      servicios: { S1: "http://s1", S2: "http://s2", S3: "http://s3", S4: "http://s4", S5: "http://s5", S6: "http://s6" },
    };
    const destino = resolverDestinoBackend("/api/v1/reportes/institucional/s-1", "", config);
    expect(destino).toEqual({ ok: true, servicio: "S6", urlDestino: "http://s6/api/v1/reportes/institucional/s-1" });
  });

  it("arma la solicitud y los valores del desglose desde el calendario y los convenios", () => {
    expect(construirSolicitud("NINGUNO", "x")).toEqual({ desglose: "NINGUNO" });
    expect(construirSolicitud("PERIODO", " 2026-1 ")).toEqual({ desglose: "PERIODO", valor: "2026-1" });
    expect(opcionesDeValor("PERIODO", ["2025-2", "2026-1"], UNIVERSIDADES).map((o) => o.valor)).toEqual(["2025-2", "2026-1"]);
    expect(opcionesDeValor("UNIVERSIDAD", [], UNIVERSIDADES)).toEqual([
      { valor: "u-ucab", etiqueta: "UCAB" },
      { valor: "u-otra", etiqueta: "Universidad Aliada" },
    ]);
    expect(opcionesDeValor("CARRERA", [], UNIVERSIDADES).map((o) => o.valor)).toEqual(["Arquitectura", "Derecho", "Ingeniería Civil"]);
    expect(opcionesDeValor("NINGUNO", ["2026-1"], UNIVERSIDADES)).toEqual([]);
  });

  it("Escenario 4: el desglose por 2026-1 muestra 80 postulantes", () => {
    const tarjetas = tarjetasCifras(
      reporte({
        desglose: "PERIODO",
        valorDesglose: "2026-1",
        cifras: {
          totalPostulantes: 80,
          becariosActivos: 12,
          presupuestoGestionado: [{ moneda: "USD", monto: 30000 }],
          presupuestoDesembolsado: [{ moneda: "USD", monto: 6000 }],
          mensajeSinDatos: null,
          motivoSinDesgloseMonetario: null,
          actualizadoEnUtc: "2026-12-17T15:00:01Z",
        },
      })
    );
    expect(tarjetas.find((t) => t.id === "postulantes")?.valor).toBe("80");
    expect(tarjetas).toHaveLength(4);
  });

  it("en el desglose por universidad o carrera el presupuesto se indica como no desglosado", () => {
    const tarjetas = tarjetasCifras(
      reporte({
        desglose: "UNIVERSIDAD",
        valorDesglose: "u-ucab",
        cifras: {
          totalPostulantes: 20,
          becariosActivos: 20,
          presupuestoGestionado: null,
          presupuestoDesembolsado: null,
          mensajeSinDatos: null,
          motivoSinDesgloseMonetario: "El presupuesto se asigna por programa y no se desglosa por universidad ni por carrera.",
          actualizadoEnUtc: "2026-12-17T15:00:01Z",
        },
      })
    );
    expect(tarjetas.find((t) => t.id === "gestionado")?.valor).toBe(MENSAJE_SIN_DESGLOSE_MONETARIO);
    // Se muestra como nota atenuada, no con el estilo de una cifra.
    expect(tarjetas.find((t) => t.id === "gestionado")?.noAplica).toBe(true);
    expect(tarjetas.find((t) => t.id === "desembolsado")?.noAplica).toBe(true);
    expect(tarjetas.find((t) => t.id === "postulantes")?.noAplica).toBe(false);
  });

  it("Escenarios 6 y 8: los mensajes de S6 se muestran tal cual y sin cifras de otro valor", () => {
    const sinDatos = reporte({
      desglose: "CARRERA",
      valorDesglose: "Arquitectura",
      mensaje: "No hay datos para la carrera Arquitectura.",
    });
    expect(mensajeVisible(sinDatos)).toBe("No hay datos para la carrera Arquitectura.");

    const periodoInexistente = interpretarError(
      new ErrorApiAscenso({ status: 404, code: "PERIODO_INEXISTENTE", detail: "El periodo 2028-1 no existe en el calendario académico." })
    );
    expect(periodoInexistente).toEqual({ accesoDenegado: false, mensaje: "El periodo 2028-1 no existe en el calendario académico." });

    const universidad = reporte({ desglose: "UNIVERSIDAD", valorDesglose: "u-ucab", mensaje: "No hay datos para la universidad seleccionada." });
    expect(mensajeVisible(universidad, UNIVERSIDADES)).toBe("No hay datos para la universidad UCAB.");
    expect(tarjetasCifras(reporte({ estado: "PREPARANDO" }))).toEqual([]);
  });

  it("Escenario 10: mientras se prepara indica el mensaje y la espera termina al estar listo", async () => {
    const respuestas: ReporteInstitucionalDto[] = [
      reporte({ estado: "PREPARANDO", mensaje: "El reporte se está preparando." }),
      reporte({ estado: "PREPARANDO", mensaje: "El reporte se está preparando." }),
      reporte({ estado: "LISTO" }),
    ];
    const consultar = vi.fn(async () => respuestas.shift()!);
    const vistos: string[] = [];

    const final = await esperarReporte({
      solicitudId: "s-1",
      consultar,
      alActualizar: (r) => vistos.push(mensajeVisible(r) ?? r.estado),
      dormir: async () => {},
    });

    expect(final?.estado).toBe("LISTO");
    expect(consultar).toHaveBeenCalledTimes(3);
    expect(vistos.slice(0, 2)).toEqual(["El reporte se está preparando.", "El reporte se está preparando."]);
  });

  it("Escenario 10: al salir de la vista la espera se cancela sin dejar temporizadores", async () => {
    vi.useFakeTimers();
    try {
      const controlador = new AbortController();
      const consultar = vi.fn(async () => reporte({ estado: "PREPARANDO", mensaje: "El reporte se está preparando." }));

      const espera = esperarReporte({ solicitudId: "s-1", consultar, senal: controlador.signal, intervaloMs: 1000 });
      await vi.advanceTimersByTimeAsync(0);
      controlador.abort();
      await espera;

      expect(consultar).toHaveBeenCalledTimes(1);
      expect(vi.getTimerCount()).toBe(0);
    } finally {
      vi.useRealTimers();
    }
  });
});
