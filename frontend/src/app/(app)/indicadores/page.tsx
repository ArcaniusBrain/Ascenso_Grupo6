import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { puedeVerPanel } from "@/lib/indicadores";
import { PanelDireccion } from "./PanelDireccion";

export default async function IndicadoresPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) redirect("/login");
  if (!puedeVerPanel(sesion)) return <p role="alert">Acceso reservado a Dirección.</p>;
  return <PanelDireccion />;
}
