import { describe, expect, it, vi } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { ExportacionAuditoriaDto, ExportacionFinancieraDto } from "@/lib/contratos/s6-fondos-auditoria";
import {
  agregarAlRegistro,
  CLAVE_REGISTRO_EXPORTACIONES,
  entradaDesdeVista,
  esperarExportacion,
  fusionarFila,
  interpretarError,
  leerRegistro,
  normalizarExportacion,
  rutaConsultaExportacion,
  type AlmacenSesion,
  type EstadoExportacionVista,
} from "@/lib/fondos-auditoria/exportaciones";

function almacenEnMemoria(inicial: Record<string, string> = {}): AlmacenSesion & { datos: Record<string, string> } {
  const datos = { ...inicial };
  return {
    datos,
    getItem: (k) => datos[k] ?? null,
    setItem: (k, v) => {
      datos[k] = v;
    },
  };
}

const sinEspera = async () => {};

function financiera(parcial: Partial<ExportacionFinancieraDto> = {}): ExportacionFinancieraDto {
  return {
    exportacionId: "ef-1",
    programaId: "p-ing",
    snapshotId: "s-1",
    formato: "CSV",
    estado: "PREPARANDO",
    mensaje: "La exportación del estado financiero está en curso.",
    solicitadoEnUtc: "2026-12-20T14:00:00Z",
    ...parcial,
  };
}

function auditoria(parcial: Partial<ExportacionAuditoriaDto> = {}): ExportacionAuditoriaDto {
  return {
    exportacionId: "au-1",
    tipo: "REGISTRO_DECISIONES",
    programaId: "p-ing",
    formato: "CSV",
    estado: "PREPARANDO",
    mensajeEstado: "La exportación se está generando.",
    solicitadoEnUtc: "2026-12-20T14:00:00Z",
    ...parcial,
  };
}

describe("normalizarExportacion (design D5)", () => {
  it("lleva el DTO financiero a la vista común con su ruta solo cuando está lista", () => {
    const enCurso = normalizarExportacion(financiera(), "financiero");
    expect(enCurso).toMatchObject({ id: "ef-1", familia: "financiero", estado: "PREPARANDO", rutaArchivo: null, tipo: null });

    const lista = normalizarExportacion(
      financiera({
        estado: "LISTO",
        mensaje: "La exportación del estado financiero está lista para descarga.",
        rutaDescarga: "/api/v1/reportes/financiero/exportaciones/ef-1/archivo",
        nombreArchivo: "estado-financiero.csv",
      }),
      "financiero"
    );
    expect(lista.rutaArchivo).toBe("/api/v1/reportes/financiero/exportaciones/ef-1/archivo");
    expect(lista.mensaje).toBe("La exportación del estado financiero está lista para descarga.");
    expect(lista.nombreArchivo).toBe("estado-financiero.csv");
  });

  it("lleva el DTO de auditoría con mensajeEstado y enlaceDescarga", () => {
    const vista = normalizarExportacion(
      auditoria({ estado: "LISTO", mensajeEstado: "La exportación de auditoría está lista para descarga.", enlaceDescarga: "/x/archivo" }),
      "auditoria"
    );
    expect(vista).toMatchObject({ tipo: "REGISTRO_DECISIONES", rutaArchivo: "/x/archivo", mensaje: "La exportación de auditoría está lista para descarga." });
  });

  it("HU-36.1 Escenario 3: FALLIDO sin ruta de descarga y con el mensaje de S6", () => {
    const vista = normalizarExportacion(
      auditoria({ estado: "FALLIDO", mensajeEstado: "No se pudo generar la exportación. Intenta de nuevo.", enlaceDescarga: null }),
      "auditoria"
    );
    expect(vista.rutaArchivo).toBeNull();
    expect(vista.mensaje).toBe("No se pudo generar la exportación. Intenta de nuevo.");
  });

  it("arma la ruta de consulta de cada familia", () => {
    expect(rutaConsultaExportacion("financiero", "e1")).toBe("/api/v1/reportes/financiero/exportaciones/e1");
    expect(rutaConsultaExportacion("auditoria", "e1")).toBe("/api/v1/reportes/auditoria/exportaciones/e1");
  });
});

describe("esperarExportacion (HU-23.1 FA-3, HU-36.1 FA-5)", () => {
  it("HU-36.1 Escenario 9: muestra «La exportación se está generando.» hasta que está lista", async () => {
    const respuestas = [auditoria(), auditoria(), auditoria({ estado: "LISTO", mensajeEstado: "La exportación de auditoría está lista para descarga.", enlaceDescarga: "/a" })];
    const mensajes: string[] = [];

    const final = await esperarExportacion({
      consultar: async () => normalizarExportacion(respuestas.shift()!, "auditoria"),
      alActualizar: (v) => mensajes.push(v.mensaje),
      dormir: sinEspera,
    });

    expect(mensajes).toEqual([
      "La exportación se está generando.",
      "La exportación se está generando.",
      "La exportación de auditoría está lista para descarga.",
    ]);
    expect(final?.estado).toBe("LISTO");
  });

  it("HU-23.1 Escenario 8: al volver a la sección se retoma el sondeo de la exportación en curso", async () => {
    const almacen = almacenEnMemoria();
    const vista = normalizarExportacion(financiera(), "financiero");
    agregarAlRegistro(almacen, entradaDesdeVista(vista, "u-finanzas"));

    // La persona sale y vuelve: la vista nueva solo tiene el registro de la sesión.
    const pendientes = leerRegistro(almacen, "u-finanzas", "financiero");
    expect(pendientes.map((e) => e.exportacionId)).toEqual(["ef-1"]);

    const respuestas = [
      financiera(),
      financiera({
        estado: "LISTO",
        mensaje: "La exportación del estado financiero está lista para descarga.",
        rutaDescarga: "/api/v1/reportes/financiero/exportaciones/ef-1/archivo",
      }),
    ];
    const consultar = vi.fn(async () => normalizarExportacion(respuestas.shift()!, "financiero"));
    const vistas: EstadoExportacionVista[] = [];

    await esperarExportacion({ consultar, alActualizar: (v) => vistas.push(v), dormir: sinEspera });

    expect(vistas.map((v) => v.mensaje)).toEqual([
      "La exportación del estado financiero está en curso.",
      "La exportación del estado financiero está lista para descarga.",
    ]);
    expect(vistas.at(-1)?.rutaArchivo).toBe("/api/v1/reportes/financiero/exportaciones/ef-1/archivo");
  });

  it("al cancelar se detiene sin dejar temporizadores activos", async () => {
    vi.useFakeTimers();
    try {
      const controlador = new AbortController();
      const consultar = vi.fn(async () => normalizarExportacion(financiera(), "financiero"));

      const promesa = esperarExportacion({ consultar, senal: controlador.signal, intervaloMs: 60_000 });
      await vi.advanceTimersByTimeAsync(0);
      expect(vi.getTimerCount()).toBe(1);

      controlador.abort();
      await promesa;

      expect(vi.getTimerCount()).toBe(0);
      expect(consultar).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });

  it("respeta el tope de intentos", async () => {
    const consultar = vi.fn(async () => normalizarExportacion(financiera(), "financiero"));
    const final = await esperarExportacion({ consultar, intentosMaximos: 3, dormir: sinEspera });
    expect(consultar).toHaveBeenCalledTimes(3);
    expect(final?.estado).toBe("PREPARANDO");
  });
});

describe("registro de la sesión", () => {
  it("descarta las exportaciones de otro usuario que usó la misma pestaña", () => {
    const almacen = almacenEnMemoria();
    agregarAlRegistro(almacen, entradaDesdeVista(normalizarExportacion(financiera({ exportacionId: "a" }), "financiero"), "u-1"));
    agregarAlRegistro(almacen, entradaDesdeVista(normalizarExportacion(auditoria({ exportacionId: "b" }), "auditoria"), "u-2"));

    expect(leerRegistro(almacen, "u-1")).toEqual([]);
    expect(leerRegistro(almacen, "u-2").map((e) => e.exportacionId)).toEqual(["b"]);
    expect(JSON.parse(almacen.datos[CLAVE_REGISTRO_EXPORTACIONES])).toHaveLength(1);
  });

  it("filtra por familia, ordena de la más reciente a la más antigua y no duplica", () => {
    const almacen = almacenEnMemoria();
    const vieja = normalizarExportacion(financiera({ exportacionId: "a", solicitadoEnUtc: "2026-12-20T10:00:00Z" }), "financiero");
    const nueva = normalizarExportacion(financiera({ exportacionId: "b", solicitadoEnUtc: "2026-12-20T11:00:00Z" }), "financiero");
    agregarAlRegistro(almacen, entradaDesdeVista(vieja, "u-1"));
    agregarAlRegistro(almacen, entradaDesdeVista(nueva, "u-1"));
    agregarAlRegistro(almacen, entradaDesdeVista(vieja, "u-1"));
    agregarAlRegistro(almacen, entradaDesdeVista(normalizarExportacion(auditoria(), "auditoria"), "u-1"));

    expect(leerRegistro(almacen, "u-1", "financiero").map((e) => e.exportacionId)).toEqual(["b", "a"]);
  });

  it("solo guarda identificadores, sin cifras ni tokens", () => {
    const almacen = almacenEnMemoria();
    agregarAlRegistro(almacen, entradaDesdeVista(normalizarExportacion(financiera(), "financiero"), "u-1"));
    expect(Object.keys(JSON.parse(almacen.datos[CLAVE_REGISTRO_EXPORTACIONES])[0]).sort()).toEqual(
      ["exportacionId", "familia", "formato", "programaId", "solicitadoEnUtc", "tipo", "usuarioId"].sort()
    );
  });

  it("un registro dañado no rompe la vista", () => {
    const almacen = almacenEnMemoria({ [CLAVE_REGISTRO_EXPORTACIONES]: "{no es json" });
    expect(leerRegistro(almacen, "u-1")).toEqual([]);
  });

  it("fusionarFila actualiza sin duplicar", () => {
    const entrada = entradaDesdeVista(normalizarExportacion(financiera(), "financiero"), "u-1");
    const primera = fusionarFila([], { entrada, vista: null, error: null });
    const segunda = fusionarFila(primera, { entrada, vista: normalizarExportacion(financiera({ estado: "LISTO" }), "financiero"), error: null });
    expect(segunda).toHaveLength(1);
    expect(segunda[0].vista?.estado).toBe("LISTO");
  });
});

describe("interpretarError", () => {
  it("el 403 es acceso denegado con el mensaje tal cual", () => {
    const error = interpretarError(
      new ErrorApiAscenso({ status: 403, detail: "Solo Dirección puede exportar información de auditoría.", code: "ACCESO_DENEGADO_AUDITORIA" }),
      "genérico"
    );
    expect(error).toEqual({ accesoDenegado: true, mensaje: "Solo Dirección puede exportar información de auditoría.", codigo: "ACCESO_DENEGADO_AUDITORIA" });
  });

  it("un error de red usa el mensaje genérico", () => {
    expect(interpretarError(new TypeError("fetch failed"), "No se pudo exportar.")).toEqual({
      accesoDenegado: false,
      mensaje: "No se pudo exportar.",
      codigo: null,
    });
  });
});
