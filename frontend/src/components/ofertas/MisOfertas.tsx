import Link from "next/link";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { fechaNumerica, situacionOferta } from "@/lib/ofertas/situacion";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { OfertaPropiaDto } from "@/lib/contratos/s4-ofertas";

/**
 * «Mis ofertas» (HU-15.1 flujo paso 8; design «Postulante o becario — Mis ofertas»): una lista de navegación, sin acción
 * primaria; cada fila abre el detalle donde se responde.
 */
export function MisOfertas({
  usuario,
  periodoActual,
  ofertas,
  error,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  ofertas: OfertaPropiaDto[];
  error: string | null;
}) {
  const pendientes = ofertas.filter((o) => o.estado.toUpperCase() === "PENDIENTE").length;
  return (
    <FranjaEstado
      tono={pendientes > 0 ? "proceso" : "inicio"}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Mis ofertas"
      subtitulo={
        pendientes > 0
          ? `Tienes ${pendientes === 1 ? "una oferta pendiente" : `${pendientes} ofertas pendientes`} de respuesta.`
          : "Las ofertas de beca que recibiste."
      }
    >
      <div className="flex flex-col gap-8">
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        <SeccionPanel titulo="Tus ofertas">
          <TablaResponsive
            titulo="Tus ofertas"
            filas={ofertas}
            claveFila={(o) => o.ofertaId}
            vacio="No tienes ofertas."
            columnas={[
              {
                id: "programa",
                encabezado: "Programa",
                principal: true,
                celda: (o) => o.nombrePrograma ?? "Programa sin nombre registrado",
              },
              { id: "periodo", encabezado: "Periodo", anchoRem: 7, celda: (o) => o.codigoPeriodo },
              {
                id: "situacion",
                encabezado: "Situación",
                anchoRem: 14,
                celda: (o) => {
                  const s = situacionOferta(o.estado, o.fechaLimite);
                  return <Estado texto={s.texto} tono={s.tono} />;
                },
              },
              { id: "limite", encabezado: "Fecha límite", anchoRem: 8, celda: (o) => fechaNumerica(o.fechaLimite) },
            ]}
            acciones={(o) => (
              <Link
                href={`/ofertas/${o.ofertaId}`}
                className="ascenso-focus text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
              >
                {o.puedeResponder ? "Abrir y responder" : "Ver oferta"}
              </Link>
            )}
          />
        </SeccionPanel>
      </div>
    </FranjaEstado>
  );
}
