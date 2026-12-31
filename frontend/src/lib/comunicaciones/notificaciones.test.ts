import { describe, expect, it } from "vitest";
import {
  MENSAJE_CORREO_MINIMO,
  MENSAJE_DIAS_ANTICIPACION_INVALIDO,
  etiquetaCanal,
  etiquetaCicloNotificacion,
  normalizarCanalNotificacion,
  normalizarCiclosNotificacion,
  normalizarEstadoEnvio,
  parsearYValidarDiasAnticipacion,
  presentacionEstadoEnvio,
  resumirLotesConFallidos,
  validarActualizacionCanales,
} from "@/lib/comunicaciones/notificaciones";
import type { RegistroEnvioDto } from "@/lib/contratos/s6-comunicaciones";

describe("notificaciones — configuración de canales por programa (HU-29.1)", () => {
  it("rechaza desactivar el correo electrónico con el mensaje literal (HU-29.1 Escenario 5)", () => {
    const res = validarActualizacionCanales(false, ["Sms"]);
    expect(res.valido).toBe(false);
    expect(res.error).toBe(MENSAJE_CORREO_MINIMO);
  });

  it("acepta activar y desactivar canales adicionales manteniendo el correo fijo (HU-29.1 Escenarios 4 y 10)", () => {
    const conSms = validarActualizacionCanales(true, ["Sms", "Sms", "Correo"]);
    expect(conSms).toEqual({ valido: true, error: null, canalesAdicionales: ["Sms"] });

    const soloCorreo = validarActualizacionCanales(true, []);
    expect(soloCorreo).toEqual({ valido: true, error: null, canalesAdicionales: [] });
  });

  it("normaliza canales desde enum numérico o texto de S6", () => {
    expect(normalizarCanalNotificacion(1)).toBe("Correo");
    expect(normalizarCanalNotificacion(2)).toBe("Sms");
    expect(normalizarCanalNotificacion("SMS")).toBe("Sms");
    expect(etiquetaCanal("Correo")).toBe("Correo electrónico");
    expect(etiquetaCanal("Sms")).toBe("SMS");
  });
});

describe("notificaciones — días de anticipación de recordatorios (HU-30.1)", () => {
  it("acepta y ordena días enteros mayores que cero sin duplicados (HU-30.1 Escenarios 1 y 3)", () => {
    expect(parsearYValidarDiasAnticipacion("2, 7, 2")).toEqual({
      valido: true,
      error: null,
      dias: [7, 2],
    });
    expect(parsearYValidarDiasAnticipacion("10")).toEqual({
      valido: true,
      error: null,
      dias: [10],
    });
  });

  it("rechaza 0, negativos y decimales con el mensaje literal (HU-30.1 Escenarios 2 y 7)", () => {
    for (const invalido of ["0", "-3", "7, 0", "2.5", "abc"]) {
      const res = parsearYValidarDiasAnticipacion(invalido);
      expect(res.valido).toBe(false);
      expect(res.error).toBe(MENSAJE_DIAS_ANTICIPACION_INVALIDO);
    }
  });
});

describe("notificaciones — trazabilidad de estados y lotes con fallidos (HU-29.1, HU-29.2)", () => {
  it("mapea estados PENDIENTE, ENTREGADO y FALLIDO tanto en texto como en enum numérico", () => {
    expect(normalizarEstadoEnvio(1)).toBe("PENDIENTE");
    expect(normalizarEstadoEnvio(2)).toBe("ENTREGADO");
    expect(normalizarEstadoEnvio(3)).toBe("FALLIDO");
    expect(presentacionEstadoEnvio("ENTREGADO")).toEqual({
      etiqueta: "Entregado",
      tono: "exito",
      codigo: "ENTREGADO",
    });
    expect(presentacionEstadoEnvio("FALLIDO")).toEqual({
      etiqueta: "Fallido",
      tono: "peligro",
      codigo: "FALLIDO",
    });
    expect(presentacionEstadoEnvio("PENDIENTE")).toEqual({
      etiqueta: "Pendiente",
      tono: "alerta",
      codigo: "PENDIENTE",
    });
  });

  it("agrupa solo los lotes que tienen envíos fallidos para reintento selectivo (HU-29.2 Escenario 4)", () => {
    const base: Omit<RegistroEnvioDto, "id" | "estado" | "loteId"> = {
      programaId: "prog-1",
      destinatarioId: "dest-1",
      destinatarioDireccion: "maria@example.com",
      hito: "RESULTADO_EVALUACION_CICLO",
      anticipacionDias: 0,
      sujetoId: "post-1",
      canal: "Correo",
      intentos: 1,
      detalleError: null,
      creadoEnUtc: "2026-12-20T12:00:00Z",
      entregadoEnUtc: null,
    };

    const registros: RegistroEnvioDto[] = [
      { ...base, id: "r1", loteId: "lote-a", estado: "ENTREGADO" },
      { ...base, id: "r2", loteId: "lote-a", estado: "FALLIDO", detalleError: "SMTP 550" },
      { ...base, id: "r3", loteId: "lote-b", estado: "ENTREGADO" },
      { ...base, id: "r4", loteId: null, estado: "FALLIDO" },
    ];

    expect(resumirLotesConFallidos(registros)).toEqual([
      { loteId: "lote-a", total: 2, pendientes: 0, entregados: 1, fallidos: 1 },
    ]);
  });
});

describe("notificaciones — normalización de ciclos desde S3 (ListaCiclosDto)", () => {
  it("normaliza ListaCiclosDto { ciclos: [...] } sin campo nombre usando programa y periodo", () => {
    const ciclos = normalizarCiclosNotificacion(
      {
        ciclos: [
          { id: "11111111-aaaa-bbbb-cccc-000000000001", programaId: "prog-ing", codigoPeriodo: "2026-2", estado: "PUBLICADO" },
          { id: "22222222-aaaa-bbbb-cccc-000000000002", programaId: "prog-otro", codigoPeriodo: "2027-1" },
          { id: "33333333-aaaa-bbbb-cccc-000000000003", programaId: "prog-sin-periodo" },
        ],
      },
      { "prog-ing": "Becas Ingeniería" }
    );

    expect(ciclos).toEqual([
      {
        id: "11111111-aaaa-bbbb-cccc-000000000001",
        programaId: "prog-ing",
        nombre: "Becas Ingeniería · 2026-2",
        codigoPeriodo: "2026-2",
        estado: "PUBLICADO",
      },
      {
        id: "22222222-aaaa-bbbb-cccc-000000000002",
        programaId: "prog-otro",
        nombre: "2027-1",
        codigoPeriodo: "2027-1",
        estado: null,
      },
      {
        id: "33333333-aaaa-bbbb-cccc-000000000003",
        programaId: "prog-sin-periodo",
        nombre: "Ciclo 33333333",
        codigoPeriodo: null,
        estado: null,
      },
    ]);

    expect(etiquetaCicloNotificacion(ciclos[0])).toBe("Becas Ingeniería · 2026-2");
    expect(etiquetaCicloNotificacion(ciclos[1])).toBe("2027-1");
    expect(etiquetaCicloNotificacion(ciclos[2])).toBe("Ciclo 33333333");
  });

  it("soporta arreglo directo [] con nombre explícito sin duplicar codigoPeriodo en la etiqueta", () => {
    const ciclos = normalizarCiclosNotificacion([
      { id: "c-1", programaId: "prog-ing", nombre: "Convocatoria Regular", codigoPeriodo: "2026-2" },
    ]);
    expect(ciclos[0].nombre).toBe("Convocatoria Regular");
    expect(etiquetaCicloNotificacion(ciclos[0])).toBe("Convocatoria Regular (2026-2)");
  });
});
