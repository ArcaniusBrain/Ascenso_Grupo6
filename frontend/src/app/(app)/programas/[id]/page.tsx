import type { Metadata } from "next";
import { notFound, redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { llamarBackendDesdeBff } from "@/lib/bff/proxy";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { ProgramaDetalleVista } from "@/components/programas/ProgramaDetalleVista";
import { PoliticaConsecuenciasSeccion } from "@/components/programas/PoliticaConsecuenciasSeccion";
import { Aviso } from "@/components/ui/Aviso";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { modeloPolitica } from "@/lib/permanencia/politica";
import type { PoliticaConsecuenciasDto } from "@/lib/contratos/s2-permanencia";
import type {
  DonanteResumenDto,
  PresupuestoProgramaDto,
  ProgramaDetalleDto,
  UniversidadResumenDto,
} from "@/lib/contratos/s2";

export const metadata: Metadata = {
  title: "Programa y presupuesto",
};

export default async function ProgramaDetallePage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }

  const { id } = await params;

  const [respDetalle, respPresupuesto, respDonantes, respUniversidades, listaPeriodos, respPolitica] =
    await Promise.all([
      llamarBackendDesdeBff({ ruta: `/api/v1/programas/${id}` }),
      llamarBackendDesdeBff({ ruta: `/api/v1/programas/${id}/presupuesto` }),
      llamarBackendDesdeBff({ ruta: "/api/v1/donantes" }),
      llamarBackendDesdeBff({ ruta: "/api/v1/universidades" }),
      cargarListaPeriodosServidor(),
      // RF-25 (mostrar-permanencia): solo el coordinador del programa y Dirección la reciben; 403 o 404 no pinta nada.
      obtenerDelServicio<PoliticaConsecuenciasDto>(
        `/api/v1/programas/${id}/politica-consecuencias`,
        "No se pudo consultar la política de consecuencias."
      ),
    ]);

  if (respDetalle.status === 404 || !respDetalle.ok || !respDetalle.bodyText) {
    notFound();
  }

  const programa = JSON.parse(respDetalle.bodyText) as ProgramaDetalleDto;
  const presupuesto =
    respPresupuesto.ok && respPresupuesto.bodyText
      ? (JSON.parse(respPresupuesto.bodyText) as PresupuestoProgramaDto)
      : null;
  const donantes =
    respDonantes.ok && respDonantes.bodyText
      ? (JSON.parse(respDonantes.bodyText) as DonanteResumenDto[])
      : [];
  const universidades =
    respUniversidades.ok && respUniversidades.bodyText
      ? (JSON.parse(respUniversidades.bodyText) as UniversidadResumenDto[])
      : [];

  return (
    <ProgramaDetalleVista
      usuario={extraerUsuarioPublico(sesion)}
      programaInicial={programa}
      presupuestoInicial={presupuesto}
      donantesCatalogo={donantes}
      universidadesCatalogo={universidades}
      periodos={listaPeriodos?.periodos ?? []}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      seccionesAdicionales={
        respPolitica.ok ? (
          <PoliticaConsecuenciasSeccion politicaInicial={respPolitica.datos} />
        ) : modeloPolitica(respPolitica).tipo === "error" ? (
          <SeccionPanel titulo="Política de consecuencias">
            <Aviso tono="peligro" className="mt-4">
              {respPolitica.mensaje}
            </Aviso>
          </SeccionPanel>
        ) : null
      }
    />
  );
}
