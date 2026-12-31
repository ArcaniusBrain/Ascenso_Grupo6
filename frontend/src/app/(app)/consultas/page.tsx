import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { BandejaConsultas } from "@/components/comunicaciones/BandejaConsultas";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import {
  cargarBandejaConsultasServidor,
  cargarProgramasMapaServidor,
  cargarReferenciasPropiasServidor,
} from "@/lib/comunicaciones/servidor";

export const metadata: Metadata = { title: "Consultas" };

/**
 * Bandeja paginada de consultas (RF-32 · HU-32.1 y HU-32.2).
 * Carga en servidor las referencias propias del usuario (S3 postulaciones y S4 historial por cédula
 * sin exponer la cédula al navegador) y el catálogo de programas de S2 para mostrar nombres legibles.
 */
export default async function ConsultasPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const [listaPeriodos, { bandeja, error }, referenciasPropias, { programas, mapaNombres }] =
    await Promise.all([
      cargarListaPeriodosServidor(),
      cargarBandejaConsultasServidor(1, 20),
      cargarReferenciasPropiasServidor(sesion),
      cargarProgramasMapaServidor(),
    ]);

  return (
    <BandejaConsultas
      usuario={extraerUsuarioPublico(sesion)}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      bandejaInicial={bandeja}
      errorInicial={error}
      referenciasPropias={referenciasPropias}
      programas={programas}
      mapaProgramas={mapaNombres}
    />
  );
}
