import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { HiloConsulta } from "@/components/comunicaciones/HiloConsulta";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import {
  cargarDetalleConsultaServidor,
  cargarProgramasMapaServidor,
} from "@/lib/comunicaciones/servidor";

export const metadata: Metadata = { title: "Detalle de consulta" };

export default async function DetalleConsultaPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const { id } = await params;
  const [listaPeriodos, detalleRes, { mapaNombres }] = await Promise.all([
    cargarListaPeriodosServidor(),
    cargarDetalleConsultaServidor(id),
    cargarProgramasMapaServidor(),
  ]);

  return (
    <HiloConsulta
      usuario={extraerUsuarioPublico(sesion)}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      consultaInicial={detalleRes.consulta}
      errorInicial={detalleRes.error}
      mapaProgramas={mapaNombres}
    />
  );
}
