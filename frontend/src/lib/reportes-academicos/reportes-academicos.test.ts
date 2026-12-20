import { afterEach, describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type {
  AlertaEntregaTardiaDto,
  AlertaMatriculaNoReconocidaDto,
  BecaSeguimientoDto,
  ReporteAcademicoDto,
} from "@/lib/contratos/s5-reportes-academicos";
import { formatearDia, formatearFechaHoraNegocio, formatearFechaLimite } from "@/lib/reportes-academicos/fechas";
import { MENSAJE_DATOS_INCOMPLETOS, VALORES_VACIOS, construirReporte } from "@/lib/reportes-academicos/formulario";
import { interpretarPlazo, rutaAlertas, rutaPlazo, trasRegistroFallido } from "@/lib/reportes-academicos/plazos";
import {
  NOMBRE_DESCONOCIDO,
  SIN_CODIGO,
  faltanNombres,
  filasAlertas,
  filasBecarios,
  filasReportes,
  mapaProgramas,
} from "@/lib/reportes-academicos/presentacion";
import { falloDesdeError, reaccionarAError } from "@/lib/reportes-academicos/respuestas";

const BECA = "bbbbbbbb-0000-0000-0000-000000000002";
const INGENIERIA = "aaaaaaaa-0000-0000-0000-000000000001";
const PROGRAMAS = mapaProgramas([{ id: INGENIERIA, nombre: "Becas Ingeniería" }]);

function reporte(parcial: Partial<ReporteAcademicoDto> = {}): ReporteAcademicoDto {
  return {
    reporteId: "r1",
    becaId: BECA,
    codigoPeriodo: "2026-2",
    promedio: 16.5,
    materiasAprobadas: 6,
    materiasReprobadas: 0,
    estadoMatricula: "Inscrito",
    estadoMatriculaClasificado: "INSCRITO",
    origen: "BECARIO",
    origenDescripcion: "Becario",
    autorId: "u1",
    entregadoUtc: "2027-02-15T14:00:00+00:00",
    tardio: false,
    ...parcial,
  };
}

describe("formulario del reporte académico (HU-24.1, HU-24.2)", () => {
  const completo = {
    codigoPeriodo: "2026-2",
    promedio: "16,5",
    materiasAprobadas: "6",
    materiasReprobadas: "0",
    estadoMatricula: "Inscrito",
  };

  it("HU-24.1 Escenario 1: 16,5 se envía como 16.5 con los cuatro datos", () => {
    expect(construirReporte(BECA, completo)).toEqual({
      ok: true,
      cuerpo: {
        becaId: BECA,
        codigoPeriodo: "2026-2",
        promedio: 16.5,
        materiasAprobadas: 6,
        materiasReprobadas: 0,
        estadoMatricula: "Inscrito",
      },
    });
    expect(construirReporte(BECA, { ...completo, promedio: "16.5" })).toMatchObject({ ok: true, cuerpo: { promedio: 16.5 } });
  });

  it("HU-24.1 Escenario 2: sin estado de matrícula no se envía y muestra el mensaje literal", () => {
    expect(construirReporte(BECA, { ...completo, estadoMatricula: "  " })).toEqual({
      ok: false,
      mensaje: "Completa promedio, materias aprobadas, materias reprobadas y estado de matrícula.",
    });
  });

  it("HU-24.2 Escenario 6: sin materias reprobadas no se envía", () => {
    expect(construirReporte(BECA, { ...completo, materiasReprobadas: "" })).toEqual({
      ok: false,
      mensaje: MENSAJE_DATOS_INCOMPLETOS,
    });
  });

  it("HU-24.1 FA-1: un dato que no se puede leer cuenta como faltante", () => {
    expect(construirReporte(BECA, { ...completo, promedio: "dieciséis" }).ok).toBe(false);
    expect(construirReporte(BECA, { ...completo, materiasAprobadas: "6,5" }).ok).toBe(false);
    expect(construirReporte(BECA, VALORES_VACIOS).ok).toBe(false);
  });

  it("un número negativo se envía: lo rechaza S5 con su propio mensaje", () => {
    expect(construirReporte(BECA, { ...completo, materiasReprobadas: "-1" })).toMatchObject({
      ok: true,
      cuerpo: { materiasReprobadas: -1 },
    });
  });
});

describe("fechas en UTC-4 (R20, design D6)", () => {
  const zonaOriginal = process.env.TZ;
  afterEach(() => {
    process.env.TZ = zonaOriginal;
  });

  it("HU-24.1 Escenario 8: 2027-02-21T04:05:00Z se lee «21 feb 2027, 00:05»", () => {
    expect(formatearFechaHoraNegocio("2027-02-21T04:05:00Z")).toBe("21 feb 2027, 00:05");
  });

  it("la fecha límite no se corre un día aunque el dispositivo esté en otra zona", () => {
    for (const zona of ["America/Los_Angeles", "Asia/Tokyo", "UTC"]) {
      process.env.TZ = zona;
      expect(formatearDia("2027-02-20")).toBe("20 feb 2027");
      expect(formatearFechaHoraNegocio("2027-02-21T04:05:00Z")).toBe("21 feb 2027, 00:05");
    }
    expect(formatearFechaLimite("2027-02-20")).toBe("20 feb 2027, 23:59 (UTC-4)");
  });
});

describe("presentación de reportes, alertas y becarios", () => {
  it("HU-24.2 Escenario 5: las filas no exponen acciones de editar ni eliminar", () => {
    const [fila] = filasReportes([reporte({ origen: "ENLACE_UNIVERSIDAD", origenDescripcion: "Universidad del Norte" })]);
    expect(fila.origen).toBe("Universidad del Norte");
    expect(Object.keys(fila).some((k) => /editar|eliminar|accion/i.test(k))).toBe(false);
  });

  it("HU-24.3 Escenario 1: el origen de la integración se muestra tal cual", () => {
    const [fila] = filasReportes([
      reporte({ origen: "API_UNIVERSIDAD", origenDescripcion: "Universidad del Norte (integración)" }),
    ]);
    expect(fila.origen).toBe("Universidad del Norte (integración)");
    expect(fila.entregado).toBe("15 feb 2027, 10:00");
  });

  it("marca la entrega tardía en ámbar y la puntual en verde, del reporte más reciente al más antiguo", () => {
    const filas = filasReportes([
      reporte({ reporteId: "viejo", entregadoUtc: "2026-08-01T12:00:00Z" }),
      reporte({ reporteId: "tarde", tardio: true, entregadoUtc: "2027-02-25T12:00:00Z" }),
    ]);
    expect(filas.map((f) => f.id)).toEqual(["tarde", "viejo"]);
    expect(filas[0].estado).toEqual({ texto: "Entrega tardía", tono: "alerta" });
    expect(filas[1].estado).toEqual({ texto: "A tiempo", tono: "exito" });
    expect(filas[0].promedio).toBe("16,5");
  });

  it("HU-24.1 Escenario 3: el mensaje de la alerta se muestra literal, con su programa y el enlace a la beca", () => {
    const alerta: AlertaEntregaTardiaDto = {
      reporteId: "r9",
      becaId: BECA,
      programaId: INGENIERIA,
      codigoPeriodo: "2026-2",
      nombreBecario: "Pedro Gómez",
      entregadoUtc: "2027-02-25T13:00:00Z",
      mensaje: "Reporte académico de Pedro Gómez entregado tarde (2026-2)",
    };
    const [fila] = filasAlertas([alerta], PROGRAMAS);
    expect(fila.mensaje).toBe("Reporte académico de Pedro Gómez entregado tarde (2026-2)");
    expect(fila.programa).toBe("Becas Ingeniería");
    expect(fila.enlaceBeca).toBe(`/becas/${BECA}`);
  });

  it("HU-24.3: la alerta de matrícula muestra el programa, o un identificador corto si S2 no respondió", () => {
    const alerta: AlertaMatriculaNoReconocidaDto = {
      reporteId: "r8",
      becaId: BECA,
      programaId: INGENIERIA,
      codigoPeriodo: "2026-2",
      nombreBecario: "Lucía Pérez",
      estadoMatricula: "En trámite especial",
      entregadoUtc: "2027-02-15T14:00:00Z",
      mensaje: 'Estado de matrícula no reconocido en el reporte de Lucía Pérez (2026-2): "En trámite especial"',
    };
    expect(filasAlertas([alerta], PROGRAMAS)[0].programa).toBe("Becas Ingeniería");
    expect(filasAlertas([alerta], mapaProgramas(null))[0].programa).toBe("Programa aaaaaaaa");
  });

  it("becarios del enlace: nombre faltante, sin código y la acción que corresponde", () => {
    const becarios: BecaSeguimientoDto[] = [
      { becaId: "b1", programaId: INGENIERIA, codigoPeriodo: "2026-2", nombreBecario: "Lucía Pérez", codigoEstudiante: "N-1001" },
      { becaId: "b2", programaId: INGENIERIA, codigoPeriodo: "2026-2", nombreBecario: null, codigoEstudiante: null },
    ];
    const filas = filasBecarios(becarios, PROGRAMAS);
    const lucia = filas.find((f) => f.becaId === "b1")!;
    const sinNombre = filas.find((f) => f.becaId === "b2")!;
    expect(lucia).toMatchObject({ codigo: "N-1001", accionCodigo: "Corregir código", enlaceDetalle: "/mi-universidad/b1" });
    expect(sinNombre).toMatchObject({ nombre: NOMBRE_DESCONOCIDO, codigo: SIN_CODIGO, accionCodigo: "Asignar código" });
    expect(faltanNombres(becarios)).toBe(true);
    expect(faltanNombres(becarios.slice(0, 1))).toBe(false);
  });
});

describe("fecha límite y errores (design D4 y D7)", () => {
  it("HU-24.1 Escenario 7: con fecha registrada se muestra hasta las 23:59 (UTC-4)", () => {
    const estado = interpretarPlazo({
      ok: true,
      datos: { plazoId: "p", programaId: INGENIERIA, codigoPeriodo: "2026-2", fechaLimite: "2027-02-20" },
    });
    expect(estado).toEqual({ tipo: "registrado", fechaLimite: "2027-02-20", texto: "20 feb 2027, 23:59 (UTC-4)" });
  });

  it("HU-24.1 Escenario 7: sin fecha (404) se ofrece el formulario con el mensaje de S5", () => {
    const mensaje = "El programa no tiene una fecha límite de reportes registrada para ese periodo.";
    expect(interpretarPlazo({ ok: false, status: 404, mensaje })).toEqual({ tipo: "sinPlazo", mensaje });
    expect(interpretarPlazo({ ok: false, status: 403, mensaje: "x" })).toEqual({ tipo: "error", mensaje: "x" });
  });

  it("un 409 al registrar la fecha se muestra tal cual y obliga a volver a consultar", () => {
    const mensaje = "El programa ya tiene una fecha límite de reportes registrada para ese periodo.";
    expect(trasRegistroFallido({ status: 409, mensaje })).toEqual({ mensaje, volverAConsultar: true });
    expect(trasRegistroFallido({ status: 422, mensaje: "y" }).volverAConsultar).toBe(false);
  });

  it("HU-24.1 Escenario 4 y HU-24.2 Escenario 3: un 404 de beca ajena no muestra datos", () => {
    expect(reaccionarAError({ status: 404, mensaje: "No se encontró la beca indicada." })).toEqual({
      tipo: "sinDatos",
      mensaje: "No se encontró la beca indicada.",
    });
  });

  it("enlace sin universidad: el 403 se muestra tal cual y sin datos", () => {
    const mensaje = "Tu cuenta de enlace no tiene una universidad aliada asignada.";
    expect(reaccionarAError(falloDesdeError(new ErrorApiAscenso({ status: 403, detail: mensaje }), "genérico"))).toEqual({
      tipo: "sinDatos",
      mensaje,
    });
  });

  it("401 vuelve a iniciar sesión; 409 y 422 quedan en el formulario", () => {
    expect(reaccionarAError({ status: 401, mensaje: "" })).toEqual({ tipo: "iniciarSesion" });
    expect(reaccionarAError({ status: 409, mensaje: "Ese código de estudiante ya está asignado a otro becario de la universidad." }).tipo).toBe(
      "formulario"
    );
    expect(reaccionarAError({ status: 422, mensaje: "Indica el código de estudiante." }).tipo).toBe("formulario");
    expect(falloDesdeError(new Error("red"), "No se pudo registrar.")).toEqual({ status: 0, mensaje: "No se pudo registrar." });
  });

  it("arma las rutas de consulta con los filtros opcionales", () => {
    expect(rutaPlazo(INGENIERIA, "2026-2")).toBe(`/api/v1/seguimiento/plazos-reporte?programaId=${INGENIERIA}&codigoPeriodo=2026-2`);
    expect(rutaAlertas("alertas-matricula-no-reconocida", { programaId: INGENIERIA })).toBe(
      `/api/v1/seguimiento/alertas-matricula-no-reconocida?programaId=${INGENIERIA}`
    );
    expect(rutaAlertas("alertas-entrega-tardia", {})).toBe("/api/v1/seguimiento/alertas-entrega-tardia");
  });
});
