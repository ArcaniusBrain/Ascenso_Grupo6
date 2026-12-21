import { describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import {
  construirSolicitudAuditoria,
  etiquetaTipoAuditoria,
  MENSAJE_ERROR_EXPORTAR,
  nombrePrograma,
  opcionesPrograma,
  VALOR_TODOS_LOS_PROGRAMAS,
} from "@/lib/fondos-auditoria/auditoria";
import { leerRegistro, solicitarExportacion, type AlmacenSesion } from "@/lib/fondos-auditoria/exportaciones";

const PROGRAMAS = [
  { id: "p-ing", nombre: "Becas Ingeniería" },
  { id: "p-salud", nombre: "Becas Salud" },
];

function almacen(): AlmacenSesion & { datos: Record<string, string> } {
  const datos: Record<string, string> = {};
  return { datos, getItem: (k) => datos[k] ?? null, setItem: (k, v) => void (datos[k] = v) };
}

/** Lo que hace la vista al exportar (la misma función que usa `AuditoriaVista`). */
function exportar(solicitar: () => Promise<never>, registro = almacen()) {
  return solicitarExportacion({ solicitar, usuarioId: "u-1", almacen: registro, filas: [], mensajeGenerico: MENSAJE_ERROR_EXPORTAR });
}

function rechazo(status: number, detail: string, code: string) {
  return async (): Promise<never> => {
    throw new ErrorApiAscenso({ status, detail, code });
  };
}

describe("HU-36.1 Escenario 1: exportar el uso de fondos de un programa", () => {
  it("el POST lleva tipo USO_FONDOS, el programa y el formato", () => {
    expect(construirSolicitudAuditoria("USO_FONDOS", "p-ing", "CSV")).toEqual({
      tipo: "USO_FONDOS",
      programaId: "p-ing",
      formato: "CSV",
    });
  });

  it("«Todos los programas» va sin programaId", () => {
    expect(construirSolicitudAuditoria("USO_FONDOS", VALOR_TODOS_LOS_PROGRAMAS, "JSON")).toEqual({
      tipo: "USO_FONDOS",
      formato: "JSON",
    });
    expect(opcionesPrograma(PROGRAMAS)[0]).toEqual({ valor: VALOR_TODOS_LOS_PROGRAMAS, etiqueta: "Todos los programas" });
    expect(nombrePrograma(PROGRAMAS, null)).toBe("Todos los programas");
    expect(nombrePrograma(PROGRAMAS, "P-ING")).toBe("Becas Ingeniería");
  });

  it("nombra la información exportada", () => {
    expect(etiquetaTipoAuditoria("REGISTRO_DECISIONES")).toBe("Registro de decisiones");
    expect(etiquetaTipoAuditoria("USO_FONDOS")).toBe("Uso de los fondos");
  });
});

describe("mensajes de S6 tal cual y sin archivo", () => {
  it("HU-36.1 Escenario 5: sin decisiones", async () => {
    const r = await exportar(rechazo(404, "No hay decisiones registradas para exportar.", "SIN_DECISIONES_PARA_EXPORTAR"));
    expect(r.ok).toBe(false);
    expect(!r.ok && r.error.mensaje).toBe("No hay decisiones registradas para exportar.");
    expect(!r.ok && r.error.accesoDenegado).toBe(false);
    expect(r.filas).toEqual([]);
  });

  it("HU-36.1 Escenario 7: programa inexistente", async () => {
    const r = await exportar(rechazo(404, "El programa indicado no existe.", "PROGRAMA_NO_ENCONTRADO"));
    expect(!r.ok && r.error.mensaje).toBe("El programa indicado no existe.");
    expect(r.filas).toEqual([]);
  });

  it("HU-36.1 Escenario 8: un rol sin la función de Dirección recibe el 403 y no se agrega fila", async () => {
    const registro = almacen();
    const r = await exportar(rechazo(403, "Solo Dirección puede exportar información de auditoría.", "ACCESO_DENEGADO_AUDITORIA"), registro);
    expect(!r.ok && r.error).toEqual({
      accesoDenegado: true,
      mensaje: "Solo Dirección puede exportar información de auditoría.",
      codigo: "ACCESO_DENEGADO_AUDITORIA",
    });
    expect(r.filas).toEqual([]);
    expect(leerRegistro(registro, "u-1")).toEqual([]);
  });
});

describe("exportación aceptada", () => {
  it("queda en el registro de la sesión y encabeza la lista", async () => {
    const registro = almacen();
    const r = await solicitarExportacion({
      solicitar: async () => ({
        id: "au-1",
        familia: "auditoria",
        estado: "PREPARANDO",
        mensaje: "La exportación se está generando.",
        rutaArchivo: null,
        nombreArchivo: null,
        programaId: "p-ing",
        tipo: "USO_FONDOS",
        formato: "CSV",
        solicitadoEnUtc: "2026-12-20T14:00:00Z",
      }),
      usuarioId: "u-1",
      almacen: registro,
      filas: [],
      mensajeGenerico: MENSAJE_ERROR_EXPORTAR,
    });

    expect(r.ok).toBe(true);
    expect(r.filas.map((f) => f.entrada.exportacionId)).toEqual(["au-1"]);
    expect(leerRegistro(registro, "u-1", "auditoria").map((e) => e.exportacionId)).toEqual(["au-1"]);
  });
});
