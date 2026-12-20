import { describe, expect, it } from "vitest";
import {
  consultaBandeja,
  consultaCalendarios,
  desplazarMes,
  hoyNegocio,
  mesActual,
  nombreMes,
  parsearEstado,
  parsearMes,
  programadosPorRegistrar,
  rangoMes,
  resumenBandeja,
} from "@/lib/desembolsos/bandeja";

describe("bandeja de desembolsos de Finanzas", () => {
  it("el 31 dic 2026 a las 23:59 de Caracas sigue en diciembre (UTC-4, R20)", () => {
    const ultimoMinuto = new Date("2027-01-01T03:59:00Z"); // 31 dic 2026 23:59 en UTC-4
    expect(mesActual(ultimoMinuto)).toEqual({ anio: 2026, mes: 12 });
    expect(hoyNegocio(ultimoMinuto)).toBe("2026-12-31");

    const medianoche = new Date("2027-01-01T04:00:00Z");
    expect(mesActual(medianoche)).toEqual({ anio: 2027, mes: 1 });
  });

  it("arma el rango del mes y el query string con los filtros", () => {
    expect(rangoMes({ anio: 2026, mes: 12 })).toEqual({ desde: "2026-12-01", hasta: "2026-12-31" });
    expect(rangoMes({ anio: 2028, mes: 2 })).toEqual({ desde: "2028-02-01", hasta: "2028-02-29" });
    expect(consultaBandeja({ mes: { anio: 2026, mes: 12 } })).toBe("?desde=2026-12-01&hasta=2026-12-31");
    expect(consultaBandeja({ mes: { anio: 2026, mes: 12 }, programaId: "p1", estado: "Programado" })).toBe(
      "?desde=2026-12-01&hasta=2026-12-31&programaId=p1&estado=Programado"
    );
    expect(consultaCalendarios("2026-2", null, true)).toBe("?periodo=2026-2&soloIncompletos=true");
  });

  it("navega entre meses y lee los parámetros de la URL", () => {
    expect(desplazarMes({ anio: 2026, mes: 12 }, 1)).toEqual({ anio: 2027, mes: 1 });
    expect(desplazarMes({ anio: 2026, mes: 1 }, -1)).toEqual({ anio: 2025, mes: 12 });
    expect(parsearMes("2026-12")).toEqual({ anio: 2026, mes: 12 });
    expect(parsearMes("2026-13")).toBeNull();
    expect(parsearMes(undefined)).toBeNull();
    expect(parsearEstado("ConIncidencia")).toBe("ConIncidencia");
    expect(parsearEstado("Inventado")).toBeNull();
    expect(nombreMes({ anio: 2026, mes: 12 })).toBe("Diciembre 2026");
  });

  it("cuenta los programados por registrar (Figma 10)", () => {
    const pendiente = { pagoId: "p", fecha: "2026-12-10", monto: 375, moneda: "USD", metodo: "pago móvil" };
    const filas = [
      { estado: "Programado" as const, pagoPendiente: null },
      { estado: "Programado" as const, pagoPendiente: null },
      { estado: "Programado" as const, pagoPendiente: pendiente },
      { estado: "Pagado" as const, pagoPendiente: null },
      { estado: "ConIncidencia" as const, pagoPendiente: null },
    ];

    expect(programadosPorRegistrar(filas)).toBe(2);
    expect(resumenBandeja({ anio: 2026, mes: 12 }, filas)).toBe("Diciembre 2026, 2 programados por registrar");
    expect(resumenBandeja({ anio: 2026, mes: 12 }, filas.slice(1))).toBe("Diciembre 2026, 1 programado por registrar");
    expect(resumenBandeja({ anio: 2026, mes: 12 }, [])).toBe("Diciembre 2026, ninguno por registrar");
  });
});
