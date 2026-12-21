import { describe, expect, it, vi } from "vitest";
import type {
  BecasSinSolicitudDto,
  RenovacionBecaDto,
  SolicitudRenovacionDto,
  SolicitudRenovacionResumenDto,
  VentanaRenovacionDto,
} from "@/lib/contratos/s4-renovacion";
import { calcularVistaRenovacion, SOLO_BECA_ACTIVA } from "@/lib/renovacion/vistaRenovacion";
import {
  debeReutilizarOperacion,
  ejecutarOperacion,
  interpretarProblema,
  SIN_CONEXION,
  siguienteOperacionId,
} from "@/lib/renovacion/operacion";
import {
  consultaSolicitudes,
  filaSolicitud,
  mensajeSinSolicitudes,
  normalizarFiltroEstado,
  normalizarFiltroPrograma,
  opcionesProgramas,
  SIN_PENDIENTES,
  SIN_PROGRAMAS,
  SIN_RESULTADOS_FILTRO,
} from "@/lib/renovacion/solicitudes";
import { admiteDecision, cuerpoDecision, cuerpoExcepcion, notaCompromiso, rutaDecision } from "@/lib/renovacion/resolucion";
import { estadoEvaluacion, estadoSolicitud } from "@/lib/renovacion/etiquetas";
import { NOTA_CIERRE, TODAS_SOLICITARON, vistaBecasSinSolicitud } from "@/lib/renovacion/becasSinSolicitud";

const VENTANA: VentanaRenovacionDto = {
  ventanaId: "v1",
  programaId: "p-ing",
  codigoPeriodo: "2027-1",
  apertura: "2026-12-01",
  cierre: "2026-12-15",
  estadoVentana: "ABIERTA",
  definidaUtc: "2026-11-20T14:00:00Z",
};

const SOLICITUD: SolicitudRenovacionDto = {
  solicitudId: "s1",
  becaId: "b1",
  estado: "PENDIENTE",
  codigoPeriodo: "2027-1",
  montoComprometido: 2000,
  moneda: "USD",
  excedeDuracionOriginal: false,
  solicitadaUtc: "2026-12-05T14:30:00Z",
};

function renovacion(cambios: Partial<RenovacionBecaDto> = {}): RenovacionBecaDto {
  return { becaId: "b1", estadoBeca: "Activa", ventana: VENTANA, solicitud: null, mensaje: null, ...cambios };
}

describe("vista de la renovación de una beca (design §3)", () => {
  it("HU-26.1 E3: sin ventana muestra el mensaje de S4 y no ofrece la acción", () => {
    const mensaje = "Aún no hay una ventana de renovación definida para tu programa.";
    const vista = calcularVistaRenovacion(renovacion({ ventana: null, mensaje }), { esTitular: true });
    expect(vista).toMatchObject({ tipo: "sinVentana", mensaje, accion: null, mostrarAviso: false });
  });

  it("HU-26.1 E4: con la ventana abierta el titular puede solicitar y ve el aviso de Figma 09", () => {
    const vista = calcularVistaRenovacion(renovacion(), { esTitular: true });
    expect(vista.tipo).toBe("puedeSolicitar");
    expect(vista.accion).toBe("solicitar");
    expect(vista.mostrarAviso).toBe(true);
    expect(vista.mensaje).toBe(
      "La ventana de renovación está abierta hasta el 15 dic 2026, 23:59. La renovación no es automática: debes solicitarla."
    );
  });

  it("HU-26.1 E5 y E8: ventana próxima o cerrada, con el literal de FA-3", () => {
    for (const estadoVentana of ["PROXIMA", "CERRADA"]) {
      const vista = calcularVistaRenovacion(renovacion({ ventana: { ...VENTANA, estadoVentana } }), { esTitular: true });
      expect(vista).toMatchObject({
        tipo: "ventanaNoAbierta",
        mensaje: "La ventana de renovación para 2027-1 no está abierta.",
        accion: null,
        mostrarAviso: false,
      });
    }
  });

  it("HU-26.1 E6: beca suspendida, con el literal de FA-4 aunque la ventana esté abierta", () => {
    const vista = calcularVistaRenovacion(renovacion({ estadoBeca: "Suspendida" }), { esTitular: true });
    expect(vista.mensaje).toBe("Solo puedes solicitar la renovación con una beca activa.");
    expect(vista.accion).toBeNull();
    expect(vista.mostrarAviso).toBe(false);
  });

  it("HU-26.2 E11: beca Inactiva, sin acción", () => {
    const vista = calcularVistaRenovacion(renovacion({ estadoBeca: "Inactiva" }), { esTitular: true });
    expect(vista).toMatchObject({ tipo: "becaNoActiva", mensaje: SOLO_BECA_ACTIVA, accion: null });
  });

  it("con solicitud la muestra como pendiente y no ofrece una segunda (Anexo B HU-26.1 #1)", () => {
    const vista = calcularVistaRenovacion(renovacion({ solicitud: SOLICITUD }), { esTitular: true });
    expect(vista.tipo).toBe("conSolicitud");
    expect(vista.mensaje).toBe("Tu solicitud de renovación para 2027-1 quedó registrada como pendiente.");
    expect(vista.accion).toBeNull();
    expect(vista.mostrarAviso).toBe(false);
  });

  it("ningún caso de coordinador ofrece «Solicitar renovación»; revisa la solicitud pendiente", () => {
    const casos = [
      renovacion(),
      renovacion({ ventana: null, mensaje: "x" }),
      renovacion({ estadoBeca: "Suspendida" }),
      renovacion({ ventana: { ...VENTANA, estadoVentana: "CERRADA" } }),
      renovacion({ solicitud: SOLICITUD }),
      renovacion({ solicitud: { ...SOLICITUD, estado: "APROBADA" } }),
    ];
    const vistas = casos.map((c) => calcularVistaRenovacion(c, { esTitular: false }));
    expect(vistas.every((v) => v.accion !== "solicitar" && !v.mostrarAviso)).toBe(true);
    expect(vistas[4].accion).toBe("revisar");
    expect(vistas[5].accion).toBeNull();
  });
});

describe("operaciones de renovación (design §5)", () => {
  it("reutiliza el operationId tras un fallo de red o un 503 y lo renueva tras el éxito", () => {
    const generar = vi.fn(() => "nuevo");
    expect(siguienteOperacionId("op-1", { ok: false, problema: { status: 503 } }, generar)).toBe("op-1");
    expect(siguienteOperacionId("op-1", { ok: false, problema: { status: 0 } }, generar)).toBe("op-1");
    expect(siguienteOperacionId("op-1", { ok: true }, generar)).toBe("nuevo");
    expect(siguienteOperacionId("op-1", { ok: false, problema: { status: 422 } }, generar)).toBe("nuevo");
    expect(debeReutilizarOperacion(409)).toBe(false);
  });

  it("HU-26.1 E10: el 409 de la ventana ya definida trae la ventana existente", () => {
    const cuerpo = JSON.stringify({
      status: 409,
      detail: "Ya existe una ventana de renovación para este programa y periodo.",
      code: "VENTANA_YA_DEFINIDA",
      ventanaExistente: VENTANA,
    });
    const problema = interpretarProblema(409, cuerpo, "No se pudo guardar la ventana.");
    expect(problema.codigo).toBe("VENTANA_YA_DEFINIDA");
    expect(problema.ventanaExistente).toEqual(VENTANA);
    expect(problema.sinDatos).toBe(false);
  });

  it("un 403 o 404 se muestra sin datos, con el detail tal cual", () => {
    const problema = interpretarProblema(403, JSON.stringify({ detail: "No tienes asignado este programa." }), "Genérico");
    expect(problema).toMatchObject({ status: 403, mensaje: "No tienes asignado este programa.", sinDatos: true });
    expect(interpretarProblema(404, "", "Genérico")).toMatchObject({ mensaje: "Genérico", sinDatos: true });
  });

  it("HU-26.2 E2: el detail de S4 se muestra tal cual", async () => {
    const detail = "El becario no tiene una evaluación de cumplimiento favorable.";
    const fetchFalso = vi.fn(async () => new Response(JSON.stringify({ detail }), { status: 422 }));
    const r = await ejecutarOperacion("/api/v1/becas/b1/renovaciones/s1/aprobar", { cuerpo: {}, mensajeGenerico: "x" }, fetchFalso);
    expect(r.ok).toBe(false);
    if (!r.ok) {
      expect(r.problema.mensaje).toBe(detail);
    }
    expect(fetchFalso).toHaveBeenCalledWith("/api/bff/api/v1/becas/b1/renovaciones/s1/aprobar", expect.objectContaining({ method: "POST" }));
  });

  it("sin conexión devuelve status 0 para reintentar con el mismo operationId", async () => {
    const r = await ejecutarOperacion("/api/v1/x", { cuerpo: {}, mensajeGenerico: "x" }, vi.fn(async () => Promise.reject(new Error("red"))));
    expect(r).toEqual({ ok: false, problema: expect.objectContaining({ status: 0, mensaje: SIN_CONEXION }) });
  });
});

describe("bandeja de solicitudes (design §1 y §6)", () => {
  const ITEM: SolicitudRenovacionResumenDto = {
    solicitudId: "s1",
    becaId: "b1",
    programaId: "p-ing",
    nombreBecario: "Pedro Pérez",
    codigoPeriodo: "2027-1",
    estado: "PENDIENTE",
    montoComprometido: 2000,
    moneda: "USD",
    excedeDuracionOriginal: false,
    solicitadaUtc: "2026-12-05T14:30:00Z",
    resultadoCumplimiento: "CUMPLE",
    periodoCumplimiento: "2026-2",
  };

  it("arma las columnas de la fila", () => {
    const fila = filaSolicitud(ITEM, new Map([["p-ing", "Becas Ingeniería"]]));
    expect(fila).toMatchObject({
      becario: "Pedro Pérez",
      programa: "Becas Ingeniería",
      periodo: "2027-1",
      solicitada: "05 dic 2026, 10:30",
      evaluacion: { texto: "Cumple, 2026-2", tono: "exito" },
      estado: { texto: "Pendiente", tono: "info" },
      href: "/renovaciones/b1/s1",
    });
    expect(fila.monto).toContain("2.000");
    expect(filaSolicitud({ ...ITEM, resultadoCumplimiento: null, periodoCumplimiento: null }, new Map()).evaluacion.texto).toBe("Sin evaluación");
  });

  it("filtra por estado, con las pendientes por defecto", () => {
    expect(normalizarFiltroEstado(undefined)).toBe("PENDIENTE");
    expect(normalizarFiltroEstado("todas")).toBe("TODAS");
    expect(normalizarFiltroEstado("cualquiera")).toBe("PENDIENTE");
    expect(consultaSolicitudes({ estado: "PENDIENTE", programaId: null })).toBe("?estado=PENDIENTE");
    expect(consultaSolicitudes({ estado: "APROBADA", programaId: "p-ing" })).toBe("?estado=APROBADA&programaId=p-ing");
  });

  it("HU-26.2 E9: solo ofrece los programas asignados", () => {
    expect(normalizarFiltroPrograma("p-salud", ["p-ing"])).toBeNull();
    expect(normalizarFiltroPrograma("p-ing", ["p-ing"])).toBe("p-ing");
    expect(
      opcionesProgramas(
        [
          { id: "p-ing", nombre: "Becas Ingeniería" },
          { id: "p-salud", nombre: "Becas Salud" },
        ],
        ["p-ing"]
      )
    ).toEqual([{ valor: "p-ing", etiqueta: "Becas Ingeniería" }]);
  });

  it("coordinador sin programas: sin filas y con su mensaje", () => {
    expect(mensajeSinSolicitudes({ estado: "PENDIENTE", programaId: null }, true)).toBe(SIN_PROGRAMAS);
    expect(mensajeSinSolicitudes({ estado: "PENDIENTE", programaId: null }, false)).toBe(SIN_PENDIENTES);
    expect(mensajeSinSolicitudes({ estado: "TODAS", programaId: null }, false)).toBe(SIN_RESULTADOS_FILTRO);
  });
});

describe("resolución y excepción (HU-26.2)", () => {
  it("HU-26.2 E1: «Cumple» con la solicitud pendiente admite la decisión", () => {
    expect(estadoEvaluacion("CUMPLE")).toEqual({ texto: "Cumple", tono: "exito" });
    expect(estadoEvaluacion("NO_CUMPLE")).toEqual({ texto: "No cumple", tono: "alerta" });
    expect(admiteDecision({ solicitud: SOLICITUD })).toBe(true);
    expect(rutaDecision("b1", "s1", "aprobar")).toBe("/api/v1/becas/b1/renovaciones/s1/aprobar");
    expect(cuerpoDecision("Cumple condiciones y hay fondos", "op")).toEqual({
      justificacion: "Cumple condiciones y hay fondos",
      operationId: "op",
    });
  });

  it("HU-26.2 E13: una solicitud rechazada se muestra «Rechazada» y ya no admite decisión", () => {
    expect(estadoSolicitud("RECHAZADA").texto).toBe("Rechazada");
    expect(admiteDecision({ solicitud: { ...SOLICITUD, estado: "RECHAZADA" } })).toBe(false);
  });

  it("HU-26.2 E12: la excepción se envía tal cual; S4 responde «Justifica la excepción.»", () => {
    expect(cuerpoExcepcion("2027-1", "", "op")).toEqual({ codigoPeriodo: "2027-1", justificacion: "", operationId: "op" });
    const problema = interpretarProblema(422, JSON.stringify({ detail: "Justifica la excepción." }), "x");
    expect(problema.mensaje).toBe("Justifica la excepción.");
  });

  it("nota del compromiso según excedeDuracionOriginal (R32)", () => {
    expect(notaCompromiso(true)).toBe("Comprometido en el presupuesto al solicitar (excede la duración original).");
    expect(notaCompromiso(false)).toBe("Cubierto por la reserva de la oferta.");
  });
});

describe("becas sin solicitud (design §7)", () => {
  const BASE: BecasSinSolicitudDto = { ventanaId: "v1", codigoPeriodo: "2027-1", estadoVentana: "ABIERTA", items: [], mensaje: null };

  it("HU-26.2 E4: con la ventana cerrada, la fila Inactiva va sin acción y sin nota", () => {
    const vista = vistaBecasSinSolicitud({
      ...BASE,
      estadoVentana: "CERRADA",
      items: [{ becaId: "b2", nombreBecario: "Ana", estado: "Inactiva", tieneExcepcion: false }],
    });
    expect(vista.filas[0]).toMatchObject({ estado: { texto: "Inactiva" }, admiteExcepcion: false });
    expect(vista.nota).toBeNull();
  });

  it("HU-26.2 E5: la fila con excepción sigue Activa y sin acción", () => {
    const vista = vistaBecasSinSolicitud({
      ...BASE,
      items: [
        { becaId: "b2", nombreBecario: "Ana", estado: "Activa", tieneExcepcion: true },
        { becaId: "b3", nombreBecario: "Luis", estado: "Activa", tieneExcepcion: false },
      ],
    });
    expect(vista.filas[0]).toMatchObject({ excepcion: "Con excepción", admiteExcepcion: false });
    expect(vista.filas[1]).toMatchObject({ excepcion: "Sin excepción", admiteExcepcion: true });
    expect(vista.nota).toBe(NOTA_CIERRE);
  });

  it("HU-26.2 E6: sin filas muestra el literal", () => {
    expect(vistaBecasSinSolicitud({ ...BASE, mensaje: TODAS_SOLICITARON }).vacio).toBe(
      "Todas las becas activas del programa solicitaron la renovación."
    );
  });
});
