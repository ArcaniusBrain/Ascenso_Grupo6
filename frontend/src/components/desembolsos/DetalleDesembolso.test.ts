import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { DetalleDesembolso } from "@/components/desembolsos/DetalleDesembolso";
import { desdeCalendario } from "@/lib/desembolsos/estados";

const fallido = desdeCalendario(
  {
    id: "d1",
    codigoPeriodo: "2026-2",
    fechaPrevista: "2026-10-01",
    monto: 300,
    moneda: "USD",
    destinatario: "Becario",
    destinatarioNombre: "Luis Pérez",
    estado: "ConIncidencia",
    pagos: [
      {
        id: "p1",
        fecha: "2026-10-01",
        monto: 300,
        moneda: "USD",
        metodo: "transferencia bancaria",
        destinatario: "Becario",
        estado: "Fallido",
        registradoPorNombre: "Ana Pérez",
        registradoEnUtc: "2026-10-01T14:00:00Z",
        confirmadoPorNombre: "Ana Pérez",
        confirmadoEnUtc: "2026-10-01T14:05:00Z",
        tipoIncidencia: "Fallido",
        incidenciaRegistradaPorNombre: "Ana Pérez",
        incidenciaRegistradaEnUtc: "2026-10-03T14:00:00Z",
        descripcionResolucion: null,
        pagoAnteriorId: null,
      },
    ],
  },
  "b1",
  "Luis Pérez"
);

describe("detalle de un desembolso", () => {
  it("Marca con el nombre del administrador (HU-20.2 Escenario 1): el personal ve «Ana Pérez» y la fecha", () => {
    const html = renderToStaticMarkup(createElement(DetalleDesembolso, { desembolso: fallido, mostrarPersonal: true }));
    expect(html).toContain("Marcado como fallido por Ana Pérez el");
    expect(html).toContain("Fallido, no pagado");
  });

  it("el becario ve el fallido como no pagado sin los nombres del personal (H8)", () => {
    const html = renderToStaticMarkup(createElement(DetalleDesembolso, { desembolso: fallido, mostrarPersonal: false }));
    expect(html).toContain("Fallido, no pagado");
    expect(html).toContain("El pago falló");
    expect(html).not.toContain("Ana Pérez");
  });
});
