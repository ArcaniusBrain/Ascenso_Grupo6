import { describe, expect, it } from "vitest";
import { esCuentaCoordinacion } from "@/lib/contratos/s1";

describe("asignación de programas en /usuarios", () => {
  it("solo se ofrece para cuentas con rol de coordinación", () => {
    expect(esCuentaCoordinacion({ nombresRoles: ["coordinador"] })).toBe(true);
    expect(esCuentaCoordinacion({ nombresRoles: ["DIRECCION", "FINANZAS"] })).toBe(false);
  });
});
