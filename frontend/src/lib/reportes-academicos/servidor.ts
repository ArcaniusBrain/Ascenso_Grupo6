import { obtenerDelServicio, type ResultadoServidor } from "@/lib/bff/servidor";
import type { ProgramaResumenDto, UniversidadDetalleDto } from "@/lib/contratos/s2";
import type { BecaSeguimientoDto } from "@/lib/contratos/s5-reportes-academicos";
import { mapaProgramas } from "@/lib/reportes-academicos/presentacion";

export interface ContextoUniversidad {
  becarios: ResultadoServidor<BecaSeguimientoDto[]>;
  /** Nombres de programa de S2; vacío si S2 no respondió (la página no falla). */
  programas: Map<string, string>;
  /** Nombre de la universidad del enlace según S2, o null. */
  nombreUniversidad: string | null;
}

/**
 * Lo que comparten las páginas del enlace (design D5): los becarios de su universidad en S5 y, solo para mostrar, los
 * nombres de los programas y de la universidad en S2.
 */
export async function cargarContextoUniversidad(universidadId: string | null | undefined): Promise<ContextoUniversidad> {
  const [becarios, programas, universidad] = await Promise.all([
    obtenerDelServicio<BecaSeguimientoDto[]>(
      "/api/v1/seguimiento/universidad/becarios",
      "No se pudieron consultar los becarios de tu universidad."
    ),
    obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudieron consultar los programas."),
    universidadId
      ? obtenerDelServicio<UniversidadDetalleDto>(
          `/api/v1/universidades/${encodeURIComponent(universidadId)}`,
          "No se pudo consultar la universidad."
        )
      : null,
  ]);

  return {
    becarios,
    programas: mapaProgramas(programas.ok ? programas.datos : null),
    nombreUniversidad: universidad?.ok ? universidad.datos.nombre : null,
  };
}
