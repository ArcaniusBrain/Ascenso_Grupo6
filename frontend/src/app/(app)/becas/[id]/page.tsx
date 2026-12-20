import type { Metadata } from "next";
import { notFound, redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { DetalleBeca } from "@/components/becas/DetalleBeca";
import type { ResumenBecaDto } from "@/lib/contratos/s4-becas";

export const metadata: Metadata = { title: "Mi beca" };

export default async function BecaPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ pestana?: string }>;
}) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const [{ id }, { pestana }] = await Promise.all([params, searchParams]);
  const [beca, listaPeriodos] = await Promise.all([
    obtenerDelServicio<ResumenBecaDto>(`/api/v1/becas/${encodeURIComponent(id)}`, "No se pudo consultar la beca."),
    cargarListaPeriodosServidor(),
  ]);
  const periodoActual = listaPeriodos?.periodoActual ?? null;

  // S4 responde 404 tanto si la beca no existe como si no es de la persona (design §5): no se revela cuál.
  if (!beca.ok && beca.status === 404) {
    notFound();
  }
  if (!beca.ok) {
    return (
      <FranjaEstado usuario={usuario} periodoActual={periodoActual} titulo="Beca">
        <Aviso tono="peligro">{beca.mensaje}</Aviso>
      </FranjaEstado>
    );
  }

  return <DetalleBeca beca={beca.datos} usuario={usuario} periodoActual={periodoActual} pestanaPedida={pestana} />;
}
