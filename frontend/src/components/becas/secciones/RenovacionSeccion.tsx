import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { AvisoRenovacion } from "@/components/renovacion/AvisoRenovacion";
import { EnlaceBoton } from "@/components/renovacion/EnlaceBoton";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import { formatearMoneda } from "@/lib/formato";
import { estadoSolicitud, estadoVentana } from "@/lib/renovacion/etiquetas";
import { formatearCierre, formatearDia, formatearInstante } from "@/lib/renovacion/fechas";
import { NOTA_MONTO } from "@/lib/renovacion/resolucion";
import { cargarRenovacionBeca } from "@/lib/renovacion/servidor";
import { calcularVistaRenovacion } from "@/lib/renovacion/vistaRenovacion";

/** Solo el becario titular solicita (S4 autoriza por rol `BECARIO` y cédula). */
function puedeSolicitar(ctx: ContextoSeccion): boolean {
  return ctx.esTitular && ctx.usuario.roles.some((r) => r.trim().toUpperCase() === "BECARIO");
}

/**
 * Aviso de «Mi beca» (Figma 09): solo con la ventana abierta, la beca activa y sin solicitud. Lleva la única acción
 * primaria de la vista; por eso la sección no repite el botón.
 */
export async function avisoRenovacion(ctx: ContextoSeccion) {
  if (!puedeSolicitar(ctx)) {
    return null;
  }
  const renovacion = await cargarRenovacionBeca(ctx.beca.becaId);
  if (!renovacion.ok) {
    return null;
  }
  const vista = calcularVistaRenovacion(renovacion.datos, { esTitular: true });
  if (!vista.mostrarAviso || !vista.ventana) {
    return null;
  }
  return <AvisoRenovacion becaId={ctx.beca.becaId} codigoPeriodo={vista.ventana.codigoPeriodo} texto={vista.mensaje} />;
}

/**
 * Pestaña «Renovación» de la beca (HU-26.1 y HU-26.2): la ventana del programa de la beca, la solicitud o el motivo por
 * el que no puede pedirse, con el mensaje literal del sistema (design §3).
 */
export async function RenovacionSeccion({ ctx }: { ctx: ContextoSeccion }) {
  const renovacion = await cargarRenovacionBeca(ctx.beca.becaId);
  if (!renovacion.ok) {
    return (
      <SeccionPanel titulo="Renovación">
        <Aviso tono={renovacion.status === 404 || renovacion.status === 403 ? "info" : "peligro"} className="mt-4">
          {renovacion.mensaje}
        </Aviso>
      </SeccionPanel>
    );
  }

  const titular = puedeSolicitar(ctx);
  const vista = calcularVistaRenovacion(renovacion.datos, { esTitular: titular });
  const { ventana, solicitud } = vista;
  const tonoMensaje = vista.tipo === "becaNoActiva" ? "alerta" : "info";

  return (
    <SeccionPanel
      titulo="Renovación"
      accion={
        vista.accion === "revisar" && solicitud ? (
          <EnlaceBoton
            variante="primario"
            href={`/renovaciones/${encodeURIComponent(ctx.beca.becaId)}/${encodeURIComponent(solicitud.solicitudId)}`}
          >
            Revisar solicitud
          </EnlaceBoton>
        ) : undefined
      }
    >
      {/* Con la ventana abierta y sin solicitud, el texto y la acción están en el aviso de arriba (Figma 09). */}
      {vista.tipo === "puedeSolicitar" && titular ? null : (
        <Aviso tono={tonoMensaje} className="mt-4">
          {vista.mensaje}
        </Aviso>
      )}

      {ventana ? (
        <div className="mt-2">
          <FilaDato conBorde etiqueta="Periodo a renovar" valor={ventana.codigoPeriodo} />
          <FilaDato conBorde etiqueta="Abre" valor={formatearDia(ventana.apertura)} />
          <FilaDato conBorde etiqueta="Cierra" valor={formatearCierre(ventana.cierre)} />
          <FilaDato
            conBorde={Boolean(solicitud)}
            etiqueta="Ventana"
            valor={<Estado {...estadoVentana(ventana.estadoVentana)} />}
          />
        </div>
      ) : null}

      {solicitud ? (
        <div>
          <FilaDato conBorde etiqueta="Solicitud" valor={<Estado {...estadoSolicitud(solicitud.estado)} />} />
          <FilaDato conBorde etiqueta="Solicitada" valor={formatearInstante(solicitud.solicitadaUtc)} />
          <FilaDato etiqueta="Monto" valor={formatearMoneda(solicitud.montoComprometido, solicitud.moneda)} />
          <p className="pt-1 text-pequeno text-[var(--color-text-muted)]">{NOTA_MONTO}</p>
        </div>
      ) : null}
    </SeccionPanel>
  );
}
