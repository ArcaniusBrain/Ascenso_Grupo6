import { describe, expect, it } from "vitest";
import { vistaEditorCalendario,
  MENSAJE_FILAS_INCOMPLETAS,
  MENSAJE_SIN_FILAS,
  abrirEditor,
  crearCuerpoCalendario,
  desembolsosEscalera,
  esFijo,
  periodoInicial,
  totalInformativo,
  trasConflicto,
} from "@/lib/desembolsos/calendario";
import type { CalendarioDesembolsosDto, DesembolsoCalendarioDto } from "@/lib/contratos/s4-desembolsos";

function d(id: string, fecha: string, monto: number, parcial: Partial<DesembolsoCalendarioDto> = {}): DesembolsoCalendarioDto {
  return {
    id,
    codigoPeriodo: "2026-2",
    fechaPrevista: fecha,
    monto,
    moneda: "USD",
    destinatario: "Becario",
    destinatarioNombre: "Luis Pérez",
    estado: "Programado",
    pagos: [],
    ...parcial,
  };
}

function calendario(desembolsos: DesembolsoCalendarioDto[], version = 3): CalendarioDesembolsosDto {
  return {
    becaId: "b1",
    postulanteId: "luis",
    programaId: "arte",
    estadoBeca: "Activa",
    modalidad: "Mensual",
    montoPorPeriodoPrograma: 1800,
    programaConfigurado: true,
    puedeEditar: true,
    motivoNoEditable: null,
    version,
    tramos: [{ codigoPeriodo: "2026-2", montoAprobado: 1800, totalProgramado: 0, moneda: "USD", origen: "Oferta" }],
    desembolsos,
  };
}

const pagoRegistrado = {
  id: "p1",
  fecha: "2026-09-10",
  monto: 600,
  moneda: "USD",
  metodo: "transferencia",
  destinatario: "Becario" as const,
  estado: "Registrado" as const,
  registradoPorNombre: "Ana Pérez",
  registradoEnUtc: "2026-09-10T14:00:00Z",
  confirmadoPorNombre: null,
  confirmadoEnUtc: null,
  tipoIncidencia: null,
  incidenciaRegistradaPorNombre: null,
  incidenciaRegistradaEnUtc: null,
  descripcionResolucion: null,
  pagoAnteriorId: null,
};

describe("editor del calendario de desembolsos (HU-19.1)", () => {
  it("Calendario mensual igual al monto del periodo: seis cuotas de 300 suman 1.800 de 1.800", () => {
    const vacio = calendario([]);
    const editor = abrirEditor(vacio, "2026-2");
    editor.filas = ["07", "08", "09", "10", "11", "12"].map((mes, i) => ({ clave: `n${i}`, fechaPrevista: `2026-${mes}-01`, monto: "300" }));

    expect(totalInformativo(vacio, editor)).toBe(1800);
    const r = crearCuerpoCalendario(editor, "USD");
    expect(r.ok).toBe(true);
    if (r.ok) {
      expect(r.cuerpo.codigoPeriodo).toBe("2026-2");
      expect(r.cuerpo.versionEsperada).toBe(3);
      expect(r.cuerpo.desembolsos).toHaveLength(6);
      expect(r.cuerpo.desembolsos[0]).toEqual({ fechaPrevista: "2026-07-01", monto: 300, moneda: "USD" });
    }
  });

  it("no envía las filas fijas: pagadas, con incidencia o con un pago registrado (D5, D8)", () => {
    const cal = calendario([
      d("pagado", "2026-08-01", 300, { estado: "Pagado" }),
      d("pendiente", "2026-09-10", 600, { pagos: [pagoRegistrado] }),
      d("libre", "2026-10-01", 300),
      d("cancelado", "2026-10-15", 200, { estado: "Cancelado" }),
    ]);

    expect(esFijo(cal.desembolsos[1])).toBe(true);
    const editor = abrirEditor(cal, "2026-2");
    expect(editor.filas.map((f) => f.clave)).toEqual(["libre"]);

    const r = crearCuerpoCalendario(editor, "USD");
    expect(r.ok && r.cuerpo.desembolsos).toEqual([{ fechaPrevista: "2026-10-01", monto: 300, moneda: "USD" }]);
    // 300 pagado + 600 pendiente + 300 escrito; el cancelado no cuenta.
    expect(totalInformativo(cal, editor)).toBe(1200);
  });

  it("Edición simultánea: el 409 conserva lo escrito y toma la versión vigente (HU-19.1 Escenario 12)", () => {
    const editor = { periodo: "2026-2", version: 3, filas: [{ clave: "a", fechaPrevista: "2026-10-01", monto: "450" }], aviso: null };
    const vigente = calendario([d("otro", "2026-10-01", 300)], 4);

    const tras = trasConflicto(editor, vigente, "Los datos cambiaron. Revisa el calendario vigente.");

    expect(tras.filas).toEqual(editor.filas);
    expect(tras.version).toBe(4);
    expect(tras.aviso).toBe("Los datos cambiaron. Revisa el calendario vigente.");
  });

  it("pide completar fecha y monto antes de enviar, sin decidir el tope", () => {
    const base = { periodo: "2026-2", version: 1, aviso: null };
    expect(crearCuerpoCalendario({ ...base, filas: [] }, "USD")).toEqual({ ok: false, error: MENSAJE_SIN_FILAS });
    expect(crearCuerpoCalendario({ ...base, filas: [{ clave: "a", fechaPrevista: "", monto: "300" }] }, "USD")).toEqual({
      ok: false,
      error: MENSAJE_FILAS_INCOMPLETAS,
    });
    expect(crearCuerpoCalendario({ ...base, filas: [{ clave: "a", fechaPrevista: "2026-10-01", monto: "0" }] }, "USD").ok).toBe(false);
    // 1.500 sobre 1.200 aprobados: lo rechaza el backend con su mensaje, la vista no.
    expect(crearCuerpoCalendario({ ...base, filas: [{ clave: "a", fechaPrevista: "2026-10-01", monto: "1500" }] }, "USD").ok).toBe(true);
  });

  it("abre el periodo actual o el primero por pagar, y la escalera muestra el fallido como no pagado", () => {
    const cal = calendario([
      d("a", "2026-09-01", 300, { estado: "Pagado" }),
      d("b", "2026-10-01", 300, {
        estado: "ConIncidencia",
        pagos: [{ ...pagoRegistrado, estado: "Fallido", tipoIncidencia: "Fallido" }],
      }),
      d("c", "2026-11-01", 300),
      d("x", "2026-11-15", 100, { estado: "Cancelado" }),
      d("viejo", "2026-04-01", 300, { codigoPeriodo: "2026-1", estado: "Pagado" }),
    ]);

    expect(periodoInicial(cal, "2026-1")).toBe("2026-1");
    expect(periodoInicial(cal, null)).toBe("2026-2");

    const escalera = desembolsosEscalera(cal, null);
    expect(escalera.map((p) => p.id)).toEqual(["a", "b", "c"]);
    expect(escalera[1]).toMatchObject({ estado: "incidencia", detalle: "$ 300, fallido, no pagado" });
    expect(escalera[0].etiqueta).toMatch(/sept?\.? 2026/);
  });
});

describe("editor o motivo del calendario para Finanzas (HU-19.1)", () => {
  it("E10: programa sin monto ni modalidad: Finanzas ve el motivo de S4 tal cual y no el editor", () => {
    const sinMonto = {
      ...calendario([]),
      programaConfigurado: false,
      montoPorPeriodoPrograma: null,
      puedeEditar: false,
      motivoNoEditable: "El programa no tiene monto ni modalidad de pago definidos.",
    };
    expect(vistaEditorCalendario(sinMonto, true, true)).toEqual({
      tipo: "motivo",
      motivo: "El programa no tiene monto ni modalidad de pago definidos.",
    });
  });

  it("E3: beca no Activa: el motivo de S4; con una beca Activa, el editor; otros roles no ven nada", () => {
    const otorgada = { ...calendario([]), puedeEditar: false, motivoNoEditable: "La beca de este becario aún no está Activa." };
    expect(vistaEditorCalendario(otorgada, true, true).tipo).toBe("motivo");
    expect(vistaEditorCalendario(calendario([]), true, true)).toEqual({ tipo: "editor" });
    expect(vistaEditorCalendario(calendario([]), false, true)).toEqual({ tipo: "nada" });
  });
});
