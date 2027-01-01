import type { UsuarioSesionPublico } from "@/lib/auth/session";

export function perfilEvaluacion(usuario: Pick<UsuarioSesionPublico, "roles" | "permisos" | "segundoFactorVerificado">) {
  if (!usuario.segundoFactorVerificado) return null;
  if (usuario.roles.includes("COORDINADOR") && usuario.permisos.includes("programas.gestionar")) return "coordinador";
  return usuario.roles.some(r => r === "COMITE" || r === "EVALUADOR") &&
    usuario.permisos.includes("evaluaciones.puntuar") ? "evaluador" : null;
}

export interface Caso {
  postulacionId: string;
  postulanteId: string;
  programaId: string;
  cicloId: string;
  periodo: string;
  carrera: string;
  version: number;
  enEvaluacion: boolean;
  conflictoPropio: boolean;
  excepcion: boolean;
  aviso: string | null;
  evaluadores: { usuarioId: string; nombre: string; vigente: boolean; conflicto: boolean }[];
  historial: { id: string; usuarioId: string; retiradaEnUtc: string | null; reemplazaId: string | null }[];
}
