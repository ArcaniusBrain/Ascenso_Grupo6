import { describe, expect, it } from "vitest";
import {
  abrirPayload,
  enmascararCorreo,
  extraerUsuarioPublico,
  normalizarCanalCodigo,
  crearSesionSellada,
  normalizarRol,
  sesionEsCompatible,
  VERSION_SESION,
  sellarPayload,
  sesionEstaVigente,
  type SesionSellada,
} from "@/lib/auth/session";

const SECRETO_PRUEBA = "secreto-prueba-ascenso-2026-con-mas-de-treinta-y-dos-bytes";

function crearSesionEjemplo(expiraEnUtc: string): SesionSellada {
  return {
    usuarioId: "11111111-1111-1111-1111-111111111111",
    correo: "coordinador@fundacionascenso.org",
    nombreCompleto: "Luis Herrera",
    roles: ["COORDINADOR"],
    permisos: ["programas.ver", "presupuesto.ver"],
    segundoFactorVerificado: true,
    selloSeguridad: "22222222-2222-2222-2222-222222222222",
    accessToken: "jwt-secreto-que-nunca-debe-salir-al-navegador",
    expiraEnUtc,
  };
}

describe("Sesión BFF sellada con AES-256-GCM (ADR-28)", () => {
  it("sella y abre una sesión íntegra y nunca expone accessToken en el perfil público", () => {
    const futura = new Date(Date.now() + 60 * 60 * 1000).toISOString();
    const sesion = crearSesionEjemplo(futura);

    const tokenSellado = sellarPayload(sesion, SECRETO_PRUEBA);
    expect(tokenSellado).not.toContain(sesion.accessToken);

    const abierta = abrirPayload<SesionSellada>(tokenSellado, SECRETO_PRUEBA);
    expect(abierta).toEqual(sesion);
    expect(sesionEstaVigente(abierta)).toBe(true);

    const publico = extraerUsuarioPublico(sesion);
    expect("accessToken" in publico).toBe(false);
    expect("selloSeguridad" in publico).toBe(false);
    expect(publico.nombreCompleto).toBe("Luis Herrera");
  });

  it("rechaza una cookie manipulada o firmada con otro secreto", () => {
    const futura = new Date(Date.now() + 60 * 60 * 1000).toISOString();
    const sellada = sellarPayload(crearSesionEjemplo(futura), SECRETO_PRUEBA);

    const alterada = `${sellada.slice(0, -2)}AA`;
    expect(abrirPayload(alterada, SECRETO_PRUEBA)).toBeNull();
    expect(abrirPayload(sellada, "otro-secreto-completamente-distinto-32-bytes")).toBeNull();
  });

  it("detecta sesiones expiradas y enmascara correos correctamente", () => {
    const vencida = new Date(Date.now() - 5000).toISOString();
    expect(sesionEstaVigente({ expiraEnUtc: vencida })).toBe(false);
    expect(enmascararCorreo("coordinador@fundacionascenso.org")).toBe("c•••••@fundacionascenso.org");
    // CanalCodigo de S1: CORREO = 0, SMS = 1.
    expect(normalizarCanalCodigo(1)).toBe("SMS");
    expect(normalizarCanalCodigo(0)).toBe("CORREO");
    expect(normalizarCanalCodigo("CORREO")).toBe("CORREO");
  });
});

describe("Sesión con el alcance de la persona (preparar-base-frontend-becas)", () => {
  const futura = () => new Date(Date.now() + 60 * 60 * 1000).toISOString();

  it("guarda cédula, universidad y programas de S1 y marca la versión", () => {
    const sesion = crearSesionSellada({
      ...crearSesionEjemplo(futura()),
      cedula: "V-12345678",
      universidadId: "u1",
      programasAsignados: ["p1", "p2"],
    });

    expect(sesion.version).toBe(VERSION_SESION);
    expect(sesion.cedula).toBe("V-12345678");
    expect(extraerUsuarioPublico(sesion).universidadId).toBe("u1");
    expect("cedula" in extraerUsuarioPublico(sesion)).toBe(false);
  });

  it("sin datos de alcance quedan vacíos, nunca indefinidos", () => {
    const sesion = crearSesionSellada(crearSesionEjemplo(futura()));
    expect(sesion.programasAsignados).toEqual([]);
    expect(sesion.cedula).toBeNull();
    expect(sesion.universidadId).toBeNull();
  });

  it("una cookie de la versión anterior obliga a iniciar sesión de nuevo", () => {
    expect(sesionEsCompatible(crearSesionEjemplo(futura()))).toBe(false);
    expect(sesionEsCompatible(crearSesionSellada(crearSesionEjemplo(futura())))).toBe(true);
  });
});

describe("roles de la sesión", () => {
  it("guarda el código del rol aunque S1 devuelva el nombre visible", () => {
    expect(normalizarRol("Dirección")).toBe("DIRECCION");
    expect(normalizarRol(" Enlace universidad ")).toBe("ENLACE_UNIVERSIDAD");
    const sesion = crearSesionSellada({
      ...crearSesionEjemplo(new Date(Date.now() + 3600000).toISOString()),
      roles: ["Coordinador", "COORDINADOR"],
    });
    expect(sesion.roles).toEqual(["COORDINADOR"]);
  });
});
