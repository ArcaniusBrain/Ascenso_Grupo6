import { describe, expect, it } from "vitest";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { DetalleOfertaDto, EstadoCompromisoBecaDto, PostulacionCandidataDto } from "@/lib/contratos/s4-ofertas";
import { AVISO_FIRMA_PENDIENTE, vistaCompromiso } from "@/lib/ofertas/compromiso";
import {
  FECHA_LIMITE_OBLIGATORIA,
  FECHA_LIMITE_VENCIDA,
  cuerpoEmision,
  hoyEnNegocio,
  montoTotalPrograma,
  operationIdDelIntento,
  validarFechaLimite,
} from "@/lib/ofertas/emision";
import {
  esTitularDeOferta,
  mensajeDeError,
  operationIdAceptacion,
  opcionesRespuesta,
  resumenFranjaOferta,
  siguientePasoTrasAceptar,
  textoQueSigue,
  tonoFranjaOferta,
  type AlmacenOperaciones,
} from "@/lib/ofertas/respuesta";
import {
  accionCandidata,
  cifrasBandeja,
  nombreCandidata,
  situacionCandidata,
  situacionOferta,
} from "@/lib/ofertas/situacion";

const MARIA = "aaaaaaaa-0000-0000-0000-000000000001";
const PEDRO = "aaaaaaaa-0000-0000-0000-000000000002";

function candidata(parcial: Partial<PostulacionCandidataDto> = {}): PostulacionCandidataDto {
  return {
    postulacionId: "p1",
    postulanteId: MARIA,
    nombrePostulante: "María Gómez",
    cedula: "V-12345678",
    cicloId: "c1",
    codigoPeriodo: "2026-2",
    estadoPostulacion: "EnEvaluacion",
    origenSeleccion: "Ranking",
    oferta: null,
    puedeGenerarOferta: true,
    ...parcial,
  };
}

function detalle(parcial: Partial<DetalleOfertaDto> = {}): DetalleOfertaDto {
  return {
    ofertaId: "o1",
    postulacionId: "p1",
    postulanteId: MARIA,
    programaId: "prog",
    nombrePrograma: "Becas Ingeniería",
    universidadId: "u1",
    cicloId: "c1",
    reservaId: "r1",
    codigoPeriodo: "2026-2",
    montoPorPeriodo: 1200,
    montoTotal: 9600,
    moneda: "USD",
    duracionPeriodos: 8,
    exigeCompromiso: true,
    condiciones: { promedioMinimo: 15, horasServicio: 20, reportesExigidos: "Notas semestrales" },
    fechaLimite: "2026-10-15",
    cartaReferencia: "ofertas/carta.pdf",
    estado: "Pendiente",
    estaExpirada: false,
    puedeResponder: true,
    mensajeEstado: null,
    version: 1,
    ...parcial,
  };
}

describe("El coordinador elige a quién ofertar entre las postulaciones seleccionadas de su programa", () => {
  it("Coordinador ve las postulaciones seleccionadas de su programa: María sin oferta y con «Generar oferta»", () => {
    const c = candidata();
    expect(situacionCandidata(c)).toEqual({ texto: "Sin oferta", tono: "neutro" });
    expect(accionCandidata(c)).toEqual({ tipo: "generar" });
    expect(nombreCandidata(c)).toBe("María Gómez");
  });

  it("Una postulación con oferta pendiente no ofrece generar otra", () => {
    const c = candidata({
      oferta: { ofertaId: "o1", estado: "Pendiente", fechaLimite: "2026-10-15" },
      puedeGenerarOferta: false,
    });
    expect(situacionCandidata(c).texto).toBe("Pendiente hasta 15 oct 2026");
    expect(accionCandidata(c)).toEqual({ tipo: "ver", ofertaId: "o1" });
  });

  it("La oferta expirada aparece como expirada", () => {
    const c = candidata({ oferta: { ofertaId: "o1", estado: "Expirada", fechaLimite: "2026-10-15" } });
    expect(situacionCandidata(c)).toEqual({ texto: "Expirada", tono: "neutro" });
  });

  it("una postulación Retirada sin oferta muestra su estado y ninguna acción", () => {
    const c = candidata({ estadoPostulacion: "Retirada", puedeGenerarOferta: false });
    expect(situacionCandidata(c).texto).toBe("Retirada");
    expect(accionCandidata(c)).toBeNull();
  });

  it("una persona sin proyectar se muestra con «—» (H9) y las cifras cuentan pendientes y aceptadas", () => {
    expect(nombreCandidata(candidata({ nombrePostulante: null }))).toBe("—");
    expect(
      cifrasBandeja([
        candidata(),
        candidata({ oferta: { ofertaId: "a", estado: "Pendiente", fechaLimite: "2026-10-15" } }),
        candidata({ oferta: { ofertaId: "b", estado: "Aceptada", fechaLimite: "2026-10-15" } }),
      ])
    ).toEqual({ seleccionadas: 3, pendientes: 1, aceptadas: 1 });
  });

  it("formatea las fechas como en Figma («15 oct 2026») sin correrlas de día", () => {
    expect(situacionOferta("Pendiente", "2026-10-15").texto).toBe("Pendiente hasta 15 oct 2026");
    expect(situacionOferta("Aceptada", "2026-10-15")).toEqual({ texto: "Aceptada", tono: "exito" });
  });
});

describe("Generación de la oferta desde la plataforma con revisión previa", () => {
  it("rechaza una fecha de ayer y acepta hoy a las 23:00 en UTC-4", () => {
    // 16/10/2026 03:00 UTC = 15/10/2026 23:00 en UTC-4.
    const ahora = new Date("2026-10-16T03:00:00Z");
    expect(hoyEnNegocio(ahora)).toBe("2026-10-15");
    expect(validarFechaLimite("2026-10-15", ahora)).toBeNull();
    expect(validarFechaLimite("2026-10-14", ahora)).toBe(FECHA_LIMITE_VENCIDA);
    expect(validarFechaLimite("", ahora)).toBe(FECHA_LIMITE_OBLIGATORIA);
  });

  it("mantiene el mismo operationId en el reintento", () => {
    let n = 0;
    const generar = () => `op-${++n}`;
    const primero = operationIdDelIntento(null, generar);
    expect(operationIdDelIntento(primero, generar)).toBe(primero);
    expect(n).toBe(1);
  });

  it("Oferta generada desde la plataforma: la solicitud no lleva código de un solo uso y el total es monto × duración", () => {
    const cuerpo = cuerpoEmision("p1", "2026-10-15", "op-1");
    expect(cuerpo).toEqual({ postulacionId: "p1", fechaLimite: "2026-10-15", operationId: "op-1" });
    expect(Object.keys(cuerpo)).not.toContain("codigo");
    expect(Object.keys(cuerpo)).not.toContain("challengeId");
    expect(montoTotalPrograma(1200, 8)).toBe(9600);
  });

  it.each([
    "El programa no tiene condiciones de permanencia definidas.",
    "Presupuesto disponible insuficiente (800 USD disponibles; requiere 9600 USD).",
    "No se pudo guardar la carta de otorgamiento. Intenta de nuevo.",
    "La postulación no admite oferta porque su estado actual es Retirada.",
  ])("muestra tal cual el motivo del sistema: %s", (detail) => {
    expect(mensajeDeError(new ErrorApiAscenso({ status: 409, detail }))).toBe(detail);
  });
});

describe("Detalle de la oferta y respuesta del titular desde la plataforma", () => {
  it("El postulante recibe la oferta: ve Aceptar y Rechazar y la fecha límite", () => {
    const d = detalle();
    expect(opcionesRespuesta(d, MARIA, ["POSTULANTE"])).toEqual({ aceptar: true, rechazar: true });
    expect(resumenFranjaOferta(d, true)).toBe("Responde antes del 15 oct 2026, 23:59");
    expect(tonoFranjaOferta(d.estado)).toBe("proceso");
  });

  it("Oferta expirada al abrirla: ve el literal y ninguna opción", () => {
    const d = detalle({
      estado: "Expirada",
      estaExpirada: true,
      puedeResponder: false,
      mensajeEstado: "Esta oferta expiró el 15/10/2026.",
    });
    expect(opcionesRespuesta(d, MARIA, ["POSTULANTE"])).toEqual({ aceptar: false, rechazar: false });
    expect(textoQueSigue(d, true)).toBe("Esta oferta expiró el 15/10/2026.");
    expect(resumenFranjaOferta(d, true)).toBeNull();
  });

  it("El coordinador ve la oferta sin poder responderla", () => {
    const d = detalle({ puedeResponder: false });
    expect(esTitularDeOferta(d, "coord", ["COORDINADOR"])).toBe(false);
    expect(opcionesRespuesta(d, "coord", ["COORDINADOR"])).toEqual({ aceptar: false, rechazar: false });
    // Aunque S4 dijera que puede responder, un coordinador nunca ve las opciones.
    expect(opcionesRespuesta(detalle(), "coord", ["COORDINADOR"]).aceptar).toBe(false);
  });

  it("Otra persona no abre la oferta: el 403 se muestra con el detalle del sistema", () => {
    expect(mensajeDeError(new ErrorApiAscenso({ status: 403, detail: "No tienes permiso para consultar esta oferta." }))).toBe(
      "No tienes permiso para consultar esta oferta."
    );
    expect(opcionesRespuesta(detalle(), PEDRO, ["POSTULANTE"]).aceptar).toBe(false);
  });

  it("No confirma el rechazo: la oferta sigue pendiente con sus opciones", () => {
    // Cancelar no llama al backend: el detalle no cambia y sigue ofreciendo responder.
    expect(opcionesRespuesta(detalle(), MARIA, ["POSTULANTE"])).toEqual({ aceptar: true, rechazar: true });
  });

  it("Rechazo confirmado: la oferta rechazada ya no tiene opciones", () => {
    const d = detalle({ estado: "Rechazada", puedeResponder: false });
    expect(opcionesRespuesta(d, MARIA, ["POSTULANTE"]).rechazar).toBe(false);
    expect(textoQueSigue(d, true)).toBe("Rechazaste esta oferta.");
  });

  it.each([
    "Esta oferta ya fue aceptada.",
    "Ya tienes una beca activa de otro programa marcado como completo.",
    "Esta oferta ya no está disponible.",
  ])("Oferta ya aceptada, doble beneficio o postulación retirada: muestra «%s» tal cual", (detail) => {
    expect(mensajeDeError(new ErrorApiAscenso({ status: 409, detail }))).toBe(detail);
  });

  it("sin detalle del sistema usa un texto genérico", () => {
    expect(mensajeDeError(new Error("red"))).toBe("No se pudo completar la operación. Intenta de nuevo.");
  });
});

describe("Siguiente paso visible tras aceptar la oferta", () => {
  it("Aceptación con compromiso exigido: beca Otorgada y firmar el compromiso", () => {
    expect(siguientePasoTrasAceptar({ becaId: "b1", estadoBeca: "Otorgada", siguientePaso: "Firmar compromiso" })).toEqual({
      texto: "Tu beca está Otorgada. El siguiente paso es firmar el compromiso.",
      enlace: { etiqueta: "Firmar compromiso", href: "/becas/b1#compromiso" },
      tono: "logrado",
    });
  });

  it("Aceptación sin compromiso: beca Activa y abrirla, sin paso de firma", () => {
    const paso = siguientePasoTrasAceptar({ becaId: "b2", estadoBeca: "Activa", siguientePaso: null });
    expect(paso.texto).toBe("Tu beca está Activa.");
    expect(paso.enlace).toEqual({ etiqueta: "Ver mi beca", href: "/becas/b2" });
  });

  it("Reintento de la misma aceptación: usa el mismo operationId guardado por oferta", () => {
    const datos = new Map<string, string>();
    const almacen: AlmacenOperaciones = { getItem: (k) => datos.get(k) ?? null, setItem: (k, v) => void datos.set(k, v) };
    let n = 0;
    const generar = () => `op-${++n}`;
    const primero = operationIdAceptacion("o1", almacen, generar);
    expect(operationIdAceptacion("o1", almacen, generar)).toBe(primero);
    expect(operationIdAceptacion("o2", almacen, generar)).not.toBe(primero);
    // Sin almacenamiento disponible igual genera uno.
    expect(operationIdAceptacion("o3", null, generar)).toBe("op-3");
  });
});

function compromiso(parcial: Partial<EstadoCompromisoBecaDto> = {}): EstadoCompromisoBecaDto {
  return {
    becaId: "b1",
    postulanteId: MARIA,
    programaId: "prog",
    estadoBeca: "Otorgada",
    estadoCompromiso: "Pendiente",
    exigeCompromiso: true,
    pendiente: true,
    firmado: false,
    condiciones: "Mantener promedio de 15 y 20 horas de servicio.",
    firmadoEnUtc: null,
    puedeFirmar: true,
    version: 1,
    ...parcial,
  };
}

describe("El becario ve y firma su compromiso desde su beca", () => {
  it("Compromiso pendiente mientras no se firma: lo ve pendiente con sus condiciones y puede firmar", () => {
    const v = vistaCompromiso(compromiso(), true);
    expect(v.estado.texto).toBe("Pendiente de firma");
    expect(v.texto).toBe(AVISO_FIRMA_PENDIENTE);
    expect(v.mostrarCondiciones).toBe(true);
    expect(v.ofrecerFirma).toBe(true);
  });

  it("Firma del compromiso: lo ve firmado con la fecha en UTC-4 y sin la opción de firmar", () => {
    // 21/10/2026 02:00 UTC = 20/10/2026 22:00 en UTC-4.
    const v = vistaCompromiso(
      compromiso({ estadoBeca: "Activa", estadoCompromiso: "Firmado", pendiente: false, firmado: true, puedeFirmar: false, firmadoEnUtc: "2026-10-21T02:00:00Z" }),
      true
    );
    expect(v.estado.texto).toBe("Firmado el 20 oct 2026");
    expect(v.ofrecerFirma).toBe(false);
  });

  it("Programa sin compromiso: indica que no lo exige y no ofrece firmar", () => {
    const v = vistaCompromiso(compromiso({ estadoCompromiso: "NoExigido", exigeCompromiso: false, pendiente: false, puedeFirmar: false }), true);
    expect(v.texto).toBe("Tu programa no exige compromiso.");
    // Sin compromiso exigido, «Mi beca» no muestra la sección.
    expect(v.aplica).toBe(false);
    expect(v.ofrecerFirma).toBe(false);
  });

  it("Doble firma: el literal del sistema se muestra tal cual", () => {
    expect(mensajeDeError(new ErrorApiAscenso({ status: 409, detail: "El compromiso de esta beca ya fue firmado." }))).toBe(
      "El compromiso de esta beca ya fue firmado."
    );
  });

  it("La beca ya no está Otorgada: no permite firmar y muestra el estado actual", () => {
    const v = vistaCompromiso(compromiso({ estadoBeca: "Revocada", puedeFirmar: false }), true);
    expect(v.ofrecerFirma).toBe(false);
    expect(v.texto).toBe("El compromiso ya no se puede firmar porque la beca está Revocada.");
  });
});

describe("El coordinador ve el compromiso sin poder firmarlo", () => {
  it("El coordinador no firma en nombre del becario", () => {
    const v = vistaCompromiso(compromiso({ puedeFirmar: false }), false);
    expect(v.estado.texto).toBe("Pendiente de firma");
    expect(v.mostrarCondiciones).toBe(true);
    expect(v.ofrecerFirma).toBe(false);
    // Aunque S4 respondiera puedeFirmar, quien no es titular no ve la opción.
    expect(vistaCompromiso(compromiso(), false).ofrecerFirma).toBe(false);
  });

  it("El coordinador ve el compromiso firmado sin el «que firmaste» de la titular (HU-17.2)", () => {
    const firmado = compromiso({ estadoBeca: "Activa", estadoCompromiso: "Firmado", pendiente: false, firmado: true, puedeFirmar: false, firmadoEnUtc: "2026-12-21T02:37:28Z" });
    expect(vistaCompromiso(firmado, true).tituloCondiciones).toBe("Condiciones que firmaste");
    expect(vistaCompromiso(firmado, false).tituloCondiciones).toBe("Condiciones del compromiso");
    expect(vistaCompromiso(compromiso(), true).tituloCondiciones).toBe("Condiciones del compromiso");
  });

  it("Otro becario no ve el compromiso ajeno: el 403 se muestra sin condiciones", () => {
    expect(mensajeDeError(new ErrorApiAscenso({ status: 403, detail: "No tienes permiso para consultar esta beca." }))).toBe(
      "No tienes permiso para consultar esta beca."
    );
  });
});

describe("sección «Compromiso» de «Mi beca» por rol", () => {
  it("la ven la titular (becaria o aún postulante) y la coordinación; Finanzas y Dirección no", async () => {
    const { entradasVisibles } = await import("@/lib/becas/pestanas");
    const { ROLES_COMPROMISO } = await import("@/lib/ofertas/compromiso");
    const entradas = [{ id: "compromiso", pestana: "mi-beca" as const, orden: 20, roles: ROLES_COMPROMISO }];
    expect(entradasVisibles(entradas, ["BECARIO"])).toHaveLength(1);
    expect(entradasVisibles(entradas, ["POSTULANTE"])).toHaveLength(1);
    expect(entradasVisibles(entradas, ["COORDINADOR"])).toHaveLength(1);
    expect(entradasVisibles(entradas, ["FINANZAS"])).toHaveLength(0);
    expect(entradasVisibles(entradas, ["DIRECCION"])).toHaveLength(0);
  });
});
