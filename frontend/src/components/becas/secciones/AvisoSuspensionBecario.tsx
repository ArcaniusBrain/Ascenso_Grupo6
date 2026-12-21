import type { ReactNode } from "react";
import { AvisoFranja } from "@/components/ui/AvisoFranja";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { SuspensionVigenteResponse } from "@/lib/contratos/s4-gestion-estado";
import { becaSuspendida, debeMostrarSuspensionBecario, textoRevision } from "@/lib/gestion-estado-beca/suspension";

export const TITULO_SUSPENSION_BECARIO = "Tu beca está suspendida";

/**
 * Aviso «Tu beca está suspendida» del becario (HU-21.1 flujo paso 8, Escenarios 1 y 5; design D3; Figma 21): franja
 * ámbar a todo el ancho bajo la franja de estado, con el motivo, lo que debe resolver y la fecha de revisión (o que se
 * resolverá de forma manual) en tres columnas desde `md`. Sin botón: «Hacer una consulta» va en la franja. Con la beca
 * no suspendida no consulta nada; una pausa la muestra el bloque de RF-27.
 *
 * Es una función y no un componente: «Mi beca» muestra solo el primer aviso que no sea `null`, así que sin suspensión
 * debe devolver `null` de verdad (un elemento JSX que luego no pinta nada taparía el aviso de otro bloque).
 */
export async function avisoSuspensionBecario(ctx: ContextoSeccion): Promise<ReactNode> {
  const { beca } = ctx;
  if (!becaSuspendida(beca.estado)) {
    return null;
  }

  const suspension = await obtenerDelServicio<SuspensionVigenteResponse>(
    `/api/v1/becas/${encodeURIComponent(beca.becaId)}/suspension`,
    "No se pudo consultar la suspensión de tu beca."
  );

  if (!suspension.ok) {
    // 404 SUSPENSION_NO_VIGENTE: la beca cambió entre el resumen y esta consulta; no se pinta.
    if (suspension.status === 404) {
      return null;
    }
    // Otro error: la beca sigue suspendida según el resumen; se avisa con el mensaje del sistema tal cual.
    return (
      <AvisoFranja
        tono="alerta"
        texto={TITULO_SUSPENSION_BECARIO}
        detalle={<p className="text-cuerpo text-[var(--color-text-primary)]">{suspension.mensaje}</p>}
      />
    );
  }
  if (!debeMostrarSuspensionBecario(beca.estado, suspension.datos)) {
    return null;
  }

  const s = suspension.datos;
  const datos = [
    { etiqueta: "Motivo", valor: s.motivo },
    { etiqueta: "Lo que debes resolver", valor: s.accionRequerida },
    { etiqueta: "Fecha de revisión", valor: textoRevision(s, "becario") },
  ];
  return (
    <AvisoFranja
      tono="alerta"
      texto={TITULO_SUSPENSION_BECARIO}
      detalle={
        <dl className="grid gap-4 md:grid-cols-3 md:gap-8">
          {datos.map((d) => (
            <div key={d.etiqueta} className="flex min-w-0 flex-col gap-1">
              <dt className="text-etiqueta font-medium leading-[1.125rem] text-[var(--color-text-warning)]">{d.etiqueta}</dt>
              <dd className="text-cuerpo leading-[1.375rem] text-[var(--color-text-primary)]">{d.valor}</dd>
            </div>
          ))}
        </dl>
      }
    />
  );
}
