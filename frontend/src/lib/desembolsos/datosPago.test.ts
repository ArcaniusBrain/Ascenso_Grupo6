import { describe, expect, it } from "vitest";
import {
  accionTitular,
  confirmacionDatosPago,
  crearCuerpoDatosPago,
  formularioDatosPagoInicial,
  interpretarConsulta,
  sinNumeroDeCuenta,
  validarDatosPago,
} from "@/lib/desembolsos/datosPago";
import type { DatosPagoDto } from "@/lib/contratos/s4-desembolsos";

const vigentes: DatosPagoDto = {
  datosPagoId: "dp1",
  becaId: "b1",
  becarioId: "luis",
  titular: "Luis Pérez",
  cedulaTitular: "V-20111222",
  banco: "Banesco",
  tipoCuenta: "Ahorro",
  numeroCuentaEnmascarado: "****1234",
  telefonoPagoMovil: null,
  bancoPagoMovil: null,
  ultimaActualizacionPorUsuarioId: "luis",
  ultimaActualizacionPorNombre: "Luis Pérez",
  ultimaActualizacionEnUtc: "2026-10-01T14:00:00Z",
  puedeModificar: true,
  version: 1,
  consultas: [],
  motivoNoModificable: null,
};

describe("datos de pago del becario (HU-20.3)", () => {
  it("Primer registro (Escenario 8): un 404 es «sin datos» y ofrece registrar", () => {
    const consulta = interpretarConsulta({ ok: false, status: 404, mensaje: "El becario aún no tiene datos de pago registrados." });
    expect(consulta.tipo).toBe("sinDatos");
    expect(accionTitular(consulta, "Activa")).toEqual({ tipo: "registrar" });

    const form = { ...formularioDatosPagoInicial(null, "Luis Pérez"), banco: "Banesco", tipoCuenta: "Ahorro", numeroCuenta: "0134-0000-1234" };
    expect(validarDatosPago(form)).toEqual({});
    expect(crearCuerpoDatosPago(form, "op", "ch", "123456")).toMatchObject({
      titular: "Luis Pérez",
      cedulaTitular: null,
      numeroCuenta: "013400001234",
      otp: { challengeId: "ch", codigo: "123456" },
    });
  });

  it("Cancelación (Escenario 7): no hay petición y el número no queda en el estado", () => {
    const form = { ...formularioDatosPagoInicial(vigentes, null), numeroCuenta: "01349999" };
    // Cancelar solo limpia el formulario: no se arma ningún cuerpo ni se pide código.
    expect(sinNumeroDeCuenta(form).numeroCuenta).toBe("");
    // El número nunca se precarga desde los datos vigentes.
    expect(formularioDatosPagoInicial(vigentes, null).numeroCuenta).toBe("");
    expect(formularioDatosPagoInicial(vigentes, null).banco).toBe("Banesco");
  });

  it("Beca revocada (Escenario 4): muestra el motivo del sistema y no ofrece modificar ni registrar", () => {
    const revocada = interpretarConsulta({
      ok: true,
      datos: { ...vigentes, puedeModificar: false, motivoNoModificable: "La beca está revocada y no recibirá más desembolsos." },
    });
    expect(accionTitular(revocada, "Revocada")).toEqual({
      tipo: "ninguna",
      motivo: "La beca está revocada y no recibirá más desembolsos.",
    });
    expect(accionTitular({ tipo: "sinDatos", mensaje: "" }, "Revocada").tipo).toBe("ninguna");
    expect(accionTitular({ tipo: "sinDatos", mensaje: "" }, "Concluida").tipo).toBe("ninguna");
    expect(accionTitular(interpretarConsulta({ ok: true, datos: vigentes }), "Activa")).toEqual({ tipo: "modificar" });
  });

  it("pide los campos obligatorios antes del código y otros errores se muestran tal cual", () => {
    expect(Object.keys(validarDatosPago(formularioDatosPagoInicial(null, null)))).toEqual([
      "titular",
      "banco",
      "tipoCuenta",
      "numeroCuenta",
    ]);
    expect(interpretarConsulta({ ok: false, status: 403, mensaje: "No tienes acceso." })).toEqual({
      tipo: "error",
      mensaje: "No tienes acceso.",
    });
  });

  it("el paso del código conserva el modo y la terminación de la cuenta después de confirmar el primer registro", () => {
    // Recorrido del 20-dic-2026: al confirmar, la consulta pasa a «datos» y el número se borra del estado; el panel
    // decía «Confirmar cambio» y «Cuenta: terminada en» sin los cuatro dígitos.
    const form = { ...formularioDatosPagoInicial(null, "María Rojas"), banco: "Banco Mercantil", tipoCuenta: "Ahorro", numeroCuenta: "0105-0123-45-6789011234" };
    const confirmacion = confirmacionDatosPago(form, false);
    const borrado = sinNumeroDeCuenta(form);
    expect(borrado.numeroCuenta).toBe("");
    expect(confirmacion).toEqual({
      modificar: false,
      resumen: [
        { etiqueta: "Titular", valor: "María Rojas" },
        { etiqueta: "Banco", valor: "Banco Mercantil" },
        { etiqueta: "Tipo de cuenta", valor: "Ahorro" },
        { etiqueta: "Cuenta", valor: "terminada en 1234" },
      ],
    });
    expect(confirmacionDatosPago(form, true).modificar).toBe(true);
  });
});
