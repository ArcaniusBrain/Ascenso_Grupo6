import { describe, expect, it } from "vitest";
import { crearSesionSellada } from "@/lib/auth/session";
import { construirCabecerasActor } from "@/lib/bff/proxy";

const base = {
  usuarioId: "u-1",
  correo: "pedro@ejemplo.org",
  nombreCompleto: "José Pérez",
  roles: ["BECARIO"],
  permisos: [],
  segundoFactorVerificado: true,
  selloSeguridad: "s",
  accessToken: "token",
  expiraEnUtc: "2099-01-01T00:00:00Z",
};

describe("cabeceras de actor del BFF", () => {
  it("envía la cédula del becario y el nombre codificado", () => {
    const cabeceras = construirCabecerasActor(crearSesionSellada({ ...base, cedula: "V-12345678" }));

    expect(cabeceras["X-Actor-Cedula"]).toBe("V-12345678");
    expect(cabeceras["X-Actor-Rol"]).toBe("BECARIO");
    expect(decodeURIComponent(cabeceras["X-Actor-Nombre"])).toBe("José Pérez");
    expect(cabeceras["X-Actor-Nombre"]).not.toContain("é");
    expect(cabeceras["X-Actor-Universidad-Id"]).toBeUndefined();
  });

  it("envía la universidad del enlace y los programas del coordinador", () => {
    const enlace = construirCabecerasActor(
      crearSesionSellada({ ...base, roles: ["ENLACE_UNIVERSIDAD"], universidadId: "univ-1" })
    );
    const coordinador = construirCabecerasActor(
      crearSesionSellada({ ...base, roles: ["COORDINADOR"], programasAsignados: ["p1", "p2"] })
    );

    expect(enlace["X-Actor-Universidad-Id"]).toBe("univ-1");
    expect(coordinador["X-Actor-Programas"]).toBe("p1,p2");
  });

  it("sin programas no envía la cabecera (el servicio no da acceso a ninguno)", () => {
    expect(construirCabecerasActor(crearSesionSellada(base))["X-Actor-Programas"]).toBeUndefined();
  });
});
