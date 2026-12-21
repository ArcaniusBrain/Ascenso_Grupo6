import { describe, expect, it } from "vitest";
import {
  accionDeFila,
  desdeCalendario,
  estadoPeldano,
  etiquetaModalidad,
  presentacionEstado,
  puedeMarcarIncidencia,
  textoDestinatario,
} from "@/lib/desembolsos/estados";
import type { DesembolsoCalendarioDto, PagoDesembolsoDto } from "@/lib/contratos/s4-desembolsos";

function pago(parcial: Partial<PagoDesembolsoDto>): PagoDesembolsoDto {
  return {
    id: "p1",
    fecha: "2026-10-01",
    monto: 300,
    moneda: "USD",
    metodo: "transferencia bancaria",
    destinatario: "Becario",
    estado: "Confirmado",
    registradoPorNombre: "Ana Pérez",
    registradoEnUtc: "2026-10-01T14:00:00Z",
    confirmadoPorNombre: "Ana Pérez",
    confirmadoEnUtc: "2026-10-01T14:05:00Z",
    tipoIncidencia: null,
    incidenciaRegistradaPorNombre: null,
    incidenciaRegistradaEnUtc: null,
    descripcionResolucion: null,
    pagoAnteriorId: null,
    ...parcial,
  };
}

function desembolso(parcial: Partial<DesembolsoCalendarioDto>): DesembolsoCalendarioDto {
  return {
    id: "d1",
    codigoPeriodo: "2026-2",
    fechaPrevista: "2026-10-01",
    monto: 300,
    moneda: "USD",
    destinatario: "Becario",
    destinatarioNombre: "Luis Pérez",
    estado: "Programado",
    pagos: [],
    ...parcial,
  };
}

describe("estados de los desembolsos", () => {
  it("El becario ve un desembolso fallido como no pagado (HU-20.2 Escenario 1)", () => {
    const fallido = desdeCalendario(
      desembolso({
        estado: "ConIncidencia",
        pagos: [pago({ estado: "Fallido", tipoIncidencia: "Fallido", incidenciaRegistradaPorNombre: "Ana Pérez" })],
      }),
      "b1",
      "Luis Pérez"
    );

    expect(fallido.tipoIncidencia).toBe("Fallido");
    expect(presentacionEstado(fallido)).toEqual({ texto: "Fallido, no pagado", tono: "peligro" });
    expect(presentacionEstado({ ...fallido, tipoIncidencia: "Devuelto" }).texto).toBe("Devuelto, no pagado");
    expect(estadoPeldano(fallido.estado)).toBe("incidencia");
  });

  it("distingue el pago registrado pendiente de confirmar del programado (HU-20.1 paso 4)", () => {
    const pendiente = desdeCalendario(desembolso({ pagos: [pago({ id: "p9", estado: "Registrado" })] }), "b1", "Luis");

    expect(pendiente.pagoPendiente?.pagoId).toBe("p9");
    expect(presentacionEstado(pendiente).texto).toBe("Pago por confirmar");
    expect(presentacionEstado({ ...pendiente, pagoPendiente: null })).toEqual({ texto: "Programado", tono: "info" });
  });

  it("cada fila de la bandeja ofrece solo la acción que admite su estado", () => {
    const pagoPendiente = { pagoId: "p", fecha: "2026-12-10", monto: 375, moneda: "USD", metodo: "pago móvil" };
    expect(accionDeFila({ estado: "Programado", pagoPendiente: null })).toBe("registrar");
    expect(accionDeFila({ estado: "Programado", pagoPendiente })).toBe("confirmar");
    expect(accionDeFila({ estado: "ConIncidencia", pagoPendiente: null })).toBe("resolver");
    expect(accionDeFila({ estado: "Pagado", pagoPendiente: null })).toBe("detalle");
    expect(accionDeFila({ estado: "Aplazado", pagoPendiente: null })).toBe("detalle");
    expect(accionDeFila({ estado: "Cancelado", pagoPendiente: null })).toBe("detalle");
    expect(puedeMarcarIncidencia({ estado: "Pagado" })).toBe(true);
    expect(puedeMarcarIncidencia({ estado: "ConIncidencia" })).toBe(false);
  });

  it("muestra el destinatario del calendario, la modalidad y omite los cancelados en la escalera", () => {
    expect(textoDestinatario({ destinatario: "Universidad", destinatarioNombre: "UCAB" })).toBe("Universidad: UCAB");
    expect(textoDestinatario({ destinatario: "Becario", destinatarioNombre: "Luis Pérez" })).toBe("Becario: Luis Pérez");
    expect(etiquetaModalidad("DirectoUniversidad")).toBe("Directo a la universidad");
    expect(etiquetaModalidad("PorPeriodo")).toBe("Por periodo");
    expect(etiquetaModalidad(null)).toBe("Sin modalidad definida");
    expect(estadoPeldano("Cancelado")).toBeNull();
    expect(estadoPeldano("Pagado")).toBe("pagado");
  });
});
