/**
 * Contratos TypeScript alineados con Ascenso.S1.Identidad (RF-37).
 */

export interface TipoUsuarioDto {
  id: string;
  nombre: string;
  permisos: string[];
  accesoFinancieroODecision: boolean;
  esEnlaceUniversidad: boolean;
  exigeSegundoFactor: boolean;
  esPredefinido: boolean;
}

export interface UsuarioDto {
  id: string;
  cedula: string;
  nombreCompleto: string;
  correo: string;
  telefono: string;
  canalPreferido: number | string;
  estado: number | string;
  esEvaluadorExterno: boolean;
  universidadId: string | null;
  tipoUsuarioIds: string[];
  nombresRoles: string[];
  requiereSegundoFactor: boolean;
  /** Programas que coordina (S1, `PUT /api/v1/usuarios/{id}/programas`); vacío si no coordina ninguno. */
  programasAsignados?: string[];
}

/** Cuenta con rol de coordinación: a ella se le asignan programas (design §4 de `preparar-base-frontend-becas`). */
export function esCuentaCoordinacion(u: Pick<UsuarioDto, "nombresRoles">): boolean {
  return u.nombresRoles.some((r) => r.trim().toUpperCase() === "COORDINADOR");
}

export function etiquetaEstadoUsuario(estado: number | string): string {
  if (estado === 1 || String(estado).toUpperCase() === "ACTIVO") {
    return "Activo";
  }
  if (estado === 2 || String(estado).toUpperCase() === "INACTIVO") {
    return "Inactivo";
  }
  if (estado === 3 || String(estado).toUpperCase() === "BLOQUEADO") {
    return "Bloqueado";
  }
  return String(estado);
}

/** `CanalCodigo` de S1: `CORREO = 0`, `SMS = 1`; también puede llegar como texto. */
export function etiquetaCanalPreferido(canal: number | string): string {
  if (canal === 1 || String(canal).toUpperCase() === "SMS") {
    return "SMS";
  }
  return "Correo";
}
