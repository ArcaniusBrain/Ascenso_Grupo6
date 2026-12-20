import { describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type {
  BecaEnPausa,
  PausasBeca,
  ReporteAcademico,
  SolicitudPausa,
  SolicitudPausaPendiente,
} from "@/lib/contratos/s4-pausas";
import { filasReporte, mensajeReactivacion, reporteMasReciente } from "@/lib/pausas/academico";
import { fechaNegocio, filasEnPausa, filasPendientes, mapaProgramas, nombrePrograma, textoBecario } from "@/lib/pausas/bandeja";
import { datosOMensaje, mensajeDeError, pideRecargar } from "@/lib/pausas/errores";
import {
  etiquetaEstadoSolicitud,
  etiquetaMotivoPausa,
  notaDuracionMaxima,
  TEXTOS_PAUSA,
  tonoEstadoSolicitud,
} from "@/lib/pausas/etiquetas";
import { armarReactivacion, armarResolucion, armarSolicitudPausa } from "@/lib/pausas/formularios";
import { puedeSolicitarPausa, vistaPausa } from "@/lib/pausas/vistaBecario";

const BECA = "11111111-1111-1111-1111-111111111111";
const PROGRAMA_A = "aaaaaaaa-0000-0000-0000-000000000001";
const PROGRAMA_B = "bbbbbbbb-0000-0000-0000-000000000002";

function solicitud(parcial: Partial<SolicitudPausa>): SolicitudPausa {
  return {
    solicitudId: "s1",
    motivo: "LICENCIA_MEDICA",
    duracionMeses: 3,
    explicacion: "",
    estado: "PENDIENTE",
    solicitadaUtc: "2027-01-10T14:00:00Z",
    resueltaUtc: null,
    justificacionResolucion: null,
    suspensionId: null,
    ...parcial,
  };
}

function pausas(parcial: Partial<PausasBeca>): PausasBeca {
  return { becaId: BECA, estado: "Activa", pausaVigente: null, solicitudes: [], ...parcial };
}

describe("formularios de la pausa: lo vacío viaja para que S4 responda el mensaje literal", () => {
  it("HU-27.1 E9: un motivo sin elegir viaja como null", () => {
    expect(armarSolicitudPausa({ motivo: "", duracion: "3", explicacion: "" }).motivo).toBeNull();
    expect(armarSolicitudPausa({ motivo: "licencia_medica", duracion: "3", explicacion: "" }).motivo).toBe("LICENCIA_MEDICA");
  });

  it("D-3: una duración vacía viaja como 0", () => {
    expect(armarSolicitudPausa({ motivo: "RETIRO_TEMPORAL", duracion: "", explicacion: "" }).duracionMeses).toBe(0);
    expect(armarSolicitudPausa({ motivo: "RETIRO_TEMPORAL", duracion: "  ", explicacion: "" }).duracionMeses).toBe(0);
    expect(armarSolicitudPausa({ motivo: "RETIRO_TEMPORAL", duracion: "6", explicacion: "" }).duracionMeses).toBe(6);
  });

  it("HU-27.1 E10 y HU-27.2 E2: una decisión o verificación sin elegir viaja como null", () => {
    expect(armarResolucion({ opcion: "", justificacion: "x" }).decision).toBeNull();
    expect(armarResolucion({ opcion: "APROBAR", justificacion: "x" }).decision).toBe("APROBAR");
    expect(armarReactivacion({ opcion: "", justificacion: "x" }).verificacion).toBeNull();
    expect(armarReactivacion({ opcion: "NO_FAVORABLE", justificacion: "x" }).verificacion).toBe("NO_FAVORABLE");
  });

  it("recorta los espacios de la explicación y de la justificación (vacía → null)", () => {
    expect(armarSolicitudPausa({ motivo: "", duracion: "", explicacion: "  Constancia  " }).explicacion).toBe("Constancia");
    expect(armarSolicitudPausa({ motivo: "", duracion: "", explicacion: "   " }).explicacion).toBeNull();
    expect(armarResolucion({ opcion: "RECHAZAR", justificacion: "  No presenta autorización  " }).justificacion).toBe(
      "No presenta autorización"
    );
    expect(armarReactivacion({ opcion: "FAVORABLE", justificacion: "" }).justificacion).toBeNull();
  });

  it("etiquetas de motivo, estado y duración máxima", () => {
    expect(etiquetaMotivoPausa("LICENCIA_MEDICA")).toBe("Licencia médica");
    expect(etiquetaMotivoPausa("RETIRO_TEMPORAL")).toBe("Retiro temporal autorizado por la universidad");
    expect(etiquetaEstadoSolicitud("APROBADA")).toBe("Aprobada");
    expect(tonoEstadoSolicitud("PENDIENTE")).toBe("info");
    expect(tonoEstadoSolicitud("RECHAZADA")).toBe("neutro");
    expect(notaDuracionMaxima(4)).toBe("La duración máxima de pausa de tu programa es de 4 meses.");
    expect(notaDuracionMaxima(null)).toBeNull();
  });
});

describe("vista del becario", () => {
  it("HU-27.1 E1 y E7: con la beca Activa puede solicitar y la solicitud pendiente se muestra como pendiente", () => {
    expect(puedeSolicitarPausa(["BECARIO"], true, "Activa")).toBe(true);
    const v = vistaPausa(pausas({ solicitudes: [solicitud({ estado: "PENDIENTE" })] }), true);
    expect(v.mostrarPanel).toBe(true);
    expect(v.avisoNoActiva).toBeNull();
    expect(etiquetaEstadoSolicitud(v.solicitudes[0].estado)).toBe("Pendiente");
  });

  it("la acción de la franja no se ofrece a la gestión ni a un titular que no es becario", () => {
    expect(puedeSolicitarPausa(["COORDINADOR"], false, "Activa")).toBe(false);
    expect(puedeSolicitarPausa(["DIRECCION"], false, "Activa")).toBe(false);
    expect(puedeSolicitarPausa(["FINANZAS"], false, "Activa")).toBe(false);
    expect(puedeSolicitarPausa(["POSTULANTE"], true, "Activa")).toBe(false);
  });

  it("HU-27.1 E3: con la beca Suspendida por otro motivo no puede solicitar y ve el aviso", () => {
    expect(puedeSolicitarPausa(["BECARIO"], true, "Suspendida")).toBe(false);
    const v = vistaPausa(pausas({ estado: "Suspendida" }), true);
    expect(v.mostrarPanel).toBe(true);
    expect(v.avisoNoActiva).toBe("Solo puedes pedir una pausa con una beca activa.");
    expect(v.pausaVigente).toBeNull();
  });

  it("HU-27.1 E8: con la beca en pausa ve el aviso y la fecha de vencimiento", () => {
    const v = vistaPausa(
      pausas({
        estado: "Suspendida",
        pausaVigente: { suspensionId: "p1", inicioUtc: "2027-01-12T15:00:00Z", fechaVencimiento: "2027-04-12" },
        solicitudes: [solicitud({ estado: "APROBADA", suspensionId: "p1" })],
      }),
      true
    );
    expect(v.avisoNoActiva).toBe(TEXTOS_PAUSA.soloBecaActiva);
    expect(v.pausaVigente?.fechaVencimiento).toBe("2027-04-12");
    expect(v.puedeReactivar).toBe(false);
  });

  it("HU-27.1 E4 y E6: la solicitud aprobada o rechazada trae su justificación, de la más reciente a la más antigua", () => {
    const v = vistaPausa(
      pausas({
        solicitudes: [
          solicitud({ solicitudId: "vieja", estado: "RECHAZADA", solicitadaUtc: "2026-11-01T12:00:00Z", justificacionResolucion: "No presenta autorización de la universidad" }),
          solicitud({ solicitudId: "nueva", estado: "APROBADA", solicitadaUtc: "2027-01-10T12:00:00Z", justificacionResolucion: "Constancia médica recibida" }),
        ],
      }),
      true
    );
    expect(v.solicitudes.map((s) => s.solicitudId)).toEqual(["nueva", "vieja"]);
    expect(v.solicitudes[0].justificacionResolucion).toBe("Constancia médica recibida");
    expect(v.solicitudes[1].justificacionResolucion).toBe("No presenta autorización de la universidad");
  });

  it("beca Activa sin solicitudes ni pausa: el panel no se muestra", () => {
    expect(vistaPausa(pausas({}), true).mostrarPanel).toBe(false);
    expect(vistaPausa(pausas({}), false).mostrarPanel).toBe(false);
  });

  it("HU-27.2 E5: el coordinador solo puede reactivar con una pausa vigente", () => {
    expect(vistaPausa(pausas({ solicitudes: [solicitud({})] }), false).puedeReactivar).toBe(false);
    const enPausa = vistaPausa(
      pausas({ estado: "Suspendida", pausaVigente: { suspensionId: "p1", inicioUtc: "2027-01-12T15:00:00Z", fechaVencimiento: "2027-04-12" } }),
      false
    );
    expect(enPausa.puedeReactivar).toBe(true);
    expect(enPausa.avisoNoActiva).toBeNull();
  });
});

describe("bandeja del coordinador", () => {
  const pendiente = (id: string, solicitadaUtc: string, programaId = PROGRAMA_A): SolicitudPausaPendiente => ({
    solicitudId: id,
    becaId: BECA,
    programaId,
    postulanteId: "p",
    nombreBecario: "Pedro Pérez",
    cedula: "V-12345678",
    motivo: "LICENCIA_MEDICA",
    duracionMeses: 3,
    explicacion: "",
    solicitadaUtc,
  });
  const enPausa = (id: string, fechaVencimiento: string, programaId = PROGRAMA_A): BecaEnPausa => ({
    becaId: id,
    programaId,
    postulanteId: "p",
    nombreBecario: null,
    cedula: null,
    suspensionId: `s-${id}`,
    inicioUtc: "2027-01-01T12:00:00Z",
    fechaVencimiento,
  });

  it("las filas llevan el nombre del programa y, si S2 falló, el identificador corto", () => {
    const mapa = mapaProgramas([{ id: PROGRAMA_A, nombre: "Becas Ingeniería" }]);
    expect(nombrePrograma(PROGRAMA_A, mapa)).toBe("Becas Ingeniería");
    expect(nombrePrograma(PROGRAMA_B, mapa)).toBe("bbbbbbbb");
    const sinS2 = filasPendientes([pendiente("x", "2027-01-01T00:00:00Z")], mapaProgramas(null));
    expect(sinS2[0].nombreProgramaMostrado).toBe("aaaaaaaa");
  });

  it("ordena las pendientes de la más antigua a la más reciente y las becas en pausa por vencimiento", () => {
    const filas = filasPendientes(
      [pendiente("reciente", "2027-01-10T00:00:00Z"), pendiente("antigua", "2027-01-02T00:00:00Z")],
      mapaProgramas(null)
    );
    expect(filas.map((f) => f.solicitudId)).toEqual(["antigua", "reciente"]);

    const pausadas = filasEnPausa([enPausa("tarde", "2027-05-01"), enPausa("pronto", "2027-03-01")], mapaProgramas(null), "2027-02-01");
    expect(pausadas.map((f) => f.becaId)).toEqual(["pronto", "tarde"]);
  });

  it("HU-27.2 E8: «Vence hoy» solo cuando la pausa vence hoy en UTC-4 (bordes de las 23:59 y las 00:00)", () => {
    // 2027-03-02 03:59 UTC = 2027-03-01 23:59 UTC-4: todavía es el día del vencimiento.
    expect(fechaNegocio(new Date("2027-03-02T03:59:00Z"))).toBe("2027-03-01");
    // 2027-03-02 04:00 UTC = 2027-03-02 00:00 UTC-4: ya es el día siguiente.
    expect(fechaNegocio(new Date("2027-03-02T04:00:00Z"))).toBe("2027-03-02");

    const lista = [enPausa("hoy", "2027-03-01"), enPausa("manana", "2027-03-02")];
    const a1159 = filasEnPausa(lista, mapaProgramas(null), fechaNegocio(new Date("2027-03-02T03:59:00Z")));
    expect(a1159.find((f) => f.becaId === "hoy")?.venceHoy).toBe(true);
    expect(a1159.find((f) => f.becaId === "manana")?.venceHoy).toBe(false);

    const a0000 = filasEnPausa(lista, mapaProgramas(null), fechaNegocio(new Date("2027-03-02T04:00:00Z")));
    expect(a0000.find((f) => f.becaId === "hoy")?.venceHoy).toBe(false);
    expect(a0000.find((f) => f.becaId === "manana")?.venceHoy).toBe(true);
  });

  it("HU-27.2 E4, E5 y E7: la lista refleja tal cual lo que devuelve S4, sin agregar becas", () => {
    expect(filasEnPausa([], mapaProgramas(null), "2027-03-02")).toEqual([]);
    const una = filasEnPausa([enPausa("b", "2027-04-01")], mapaProgramas(null), "2027-03-02");
    expect(una).toHaveLength(1);
    expect(una[0].becaId).toBe("b");
  });

  it("muestra al becario con su cédula o un texto si S4 no tiene el nombre", () => {
    expect(textoBecario("Pedro Pérez", "V-12345678")).toBe("Pedro Pérez · V-12345678");
    expect(textoBecario(null, null)).toBe("Becario sin nombre registrado");
  });
});

describe("información académica y errores", () => {
  const reporte = (id: string, entregadoUtc: string, tardio = false): ReporteAcademico => ({
    reporteId: id,
    becaId: BECA,
    codigoPeriodo: "2026-2",
    promedio: 17.4,
    materiasAprobadas: 6,
    materiasReprobadas: 0,
    estadoMatricula: "Inscrito",
    estadoMatriculaClasificado: "Vigente",
    origen: "Becario",
    origenDescripcion: "Entregado por el becario",
    autorId: "a",
    entregadoUtc,
    tardio,
  });

  it("HU-27.2 E1: elige el reporte más reciente por fecha de entrega", () => {
    const r = reporteMasReciente([reporte("viejo", "2026-07-01T12:00:00Z"), reporte("nuevo", "2026-12-10T12:00:00Z"), reporte("medio", "2026-09-01T12:00:00Z")]);
    expect(r?.reporteId).toBe("nuevo");
    const filas = filasReporte(reporte("t", "2026-12-10T12:00:00Z", true));
    expect(filas.map((f) => f.etiqueta)).toEqual([
      "Periodo",
      "Promedio",
      "Materias aprobadas",
      "Materias reprobadas",
      "Estado de matrícula",
      "Origen",
      "Entregado",
    ]);
    expect(filas[6].valor).toContain("entregado tarde");
  });

  it("sin reportes: estado vacío", () => {
    expect(reporteMasReciente([])).toBeNull();
    expect(TEXTOS_PAUSA.sinReportes).toBe("No hay reportes académicos registrados para esta beca.");
  });

  it("los detail de S4 se muestran tal cual", () => {
    const literales = [
      "La pausa no puede superar la duración máxima del programa (4 meses).",
      "Justifica la decisión sobre la pausa.",
      "La beca ya no está activa. No se puede aplicar la pausa.",
      "Debes verificar el estatus académico antes de reactivar.",
    ];
    for (const detail of literales) {
      const error = new ErrorApiAscenso({ status: 422, detail });
      expect(mensajeDeError(error, "No se pudo registrar.")).toBe(detail);
    }
    expect(mensajeDeError("raro", "No se pudo registrar.")).toBe("No se pudo registrar.");
    expect(pideRecargar(new ErrorApiAscenso({ status: 409, detail: "La beca ya no está activa. No se puede aplicar la pausa." }))).toBe(true);
    expect(pideRecargar(new ErrorApiAscenso({ status: 422, detail: "x" }))).toBe(false);
  });

  it("un 403 deja la vista sin datos y con el mensaje del sistema", () => {
    const v = datosOMensaje<SolicitudPausaPendiente[]>({ ok: false, status: 403, mensaje: "No tienes permiso para gestionar esta beca." });
    expect(v.datos).toBeNull();
    expect(v.mensaje).toBe("No tienes permiso para gestionar esta beca.");
    expect(datosOMensaje({ ok: true, datos: [1] })).toEqual({ datos: [1], mensaje: null });
  });

  it("la confirmación de la reactivación depende del estado que devuelve S4", () => {
    expect(mensajeReactivacion("Activa")).toBe("La beca quedó activa.");
    expect(mensajeReactivacion("Suspendida")).toBe("La verificación quedó registrada. La beca sigue suspendida.");
  });
});
