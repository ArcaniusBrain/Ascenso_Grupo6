import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { llamarBackendDesdeBff } from "@/lib/bff/proxy";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { ReporteInstitucionalVista } from "@/components/reportes/ReporteInstitucionalVista";
import type { UniversidadDetalleDto, UniversidadResumenDto } from "@/lib/contratos/s2";
import type { UniversidadConCarreras } from "@/lib/reporteInstitucional";

export const metadata: Metadata = {
  title: "Reporte institucional",
};

/**
 * Reporte consolidado institucional para Dirección (RF-34 · HU-34.1). Los periodos salen del calendario
 * académico (HU-38.1) y las universidades y carreras de los convenios (HU-14.1), ambos desde S2 por el BFF.
 * La autorización la decide S6: otro rol recibe acceso denegado sin cifras.
 */
export default async function ReporteInstitucionalPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const [listaPeriodos, respUniversidades] = await Promise.all([
    cargarListaPeriodosServidor(),
    llamarBackendDesdeBff({ ruta: "/api/v1/universidades" }),
  ]);

  let resumenes: UniversidadResumenDto[] = [];
  let errorCarga: string | null = null;
  if (respUniversidades.ok && respUniversidades.bodyText) {
    resumenes = JSON.parse(respUniversidades.bodyText) as UniversidadResumenDto[];
  } else {
    errorCarga = "No se pudieron cargar las universidades de los convenios para el desglose.";
  }

  const universidades: UniversidadConCarreras[] = await Promise.all(
    resumenes.map(async (u) => {
      const detalle = await llamarBackendDesdeBff({ ruta: `/api/v1/universidades/${u.id}` });
      const carreras =
        detalle.ok && detalle.bodyText
          ? (JSON.parse(detalle.bodyText) as UniversidadDetalleDto).carreras.map((c) => c.nombre)
          : [];
      return { id: u.id, nombre: u.nombre, carreras };
    })
  );

  return (
    <ReporteInstitucionalVista
      usuario={extraerUsuarioPublico(sesion)}
      periodos={(listaPeriodos?.periodos ?? []).map((p) => p.codigo)}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      universidades={universidades}
      errorCarga={errorCarga}
    />
  );
}
