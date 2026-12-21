import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { DetalleOferta } from "@/components/ofertas/DetalleOferta";
import type { DetalleOfertaDto } from "@/lib/contratos/s4-ofertas";

export const metadata: Metadata = { title: "Oferta de beca" };

/**
 * Detalle de una oferta (HU-15.1 Escenarios 5 y 6, HU-16.1, HU-16.2): S4 decide quién la abre. Un 403 o 404 muestra
 * el mensaje del sistema tal cual («No tienes permiso para consultar esta oferta.», «La oferta no existe.») sin datos.
 */
export default async function OfertaPage({ params }: { params: Promise<{ id: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [{ id }, listaPeriodos] = await Promise.all([params, cargarListaPeriodosServidor()]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;
  const oferta = await obtenerDelServicio<DetalleOfertaDto>(
    `/api/v1/ofertas/${encodeURIComponent(id)}`,
    "No se pudo consultar la oferta."
  );

  if (!oferta.ok) {
    return (
      <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Oferta de beca">
        <Aviso tono="peligro">{oferta.mensaje}</Aviso>
      </FranjaEstado>
    );
  }

  return <DetalleOferta oferta={oferta.datos} usuario={usuario} periodoActual={periodoActual} />;
}
