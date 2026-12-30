import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { BandejaEvaluacion } from "@/components/evaluaciones/BandejaEvaluacion";
import { perfilEvaluacion } from "@/lib/evaluaciones";
import { llamarBackendDesdeBff } from "@/lib/bff/proxy";

export const metadata = { title: "Evaluación y conflictos" };

export default async function EvaluacionesPage() {
  const sesion = await leerSesionServidor();
  if (!sesion) redirect("/login");
  const perfil = perfilEvaluacion(sesion);
  if (!perfil) redirect("/inicio");
  const respuesta = await llamarBackendDesdeBff({ ruta: "/api/v1/evaluaciones/casos" });
  return <BandejaEvaluacion coordinador={perfil === "coordinador"}
    inicial={respuesta.ok ? JSON.parse(respuesta.bodyText) : null} />;
}
