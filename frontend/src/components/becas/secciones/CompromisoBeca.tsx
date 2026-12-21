import { cache } from "react";
import { FileSignature } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { AvisoFranja } from "@/components/ui/AvisoFranja";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { FirmarCompromiso } from "@/components/becas/secciones/FirmarCompromiso";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { AVISO_FIRMA_PENDIENTE, vistaCompromiso } from "@/lib/ofertas/compromiso";
import type { ContextoSeccion } from "@/lib/becas/secciones";
import type { EstadoCompromisoBecaDto } from "@/lib/contratos/s4-ofertas";

/** Una sola consulta por petición aunque la usen la sección y el aviso. */
const cargarCompromiso = cache((becaId: string) =>
  obtenerDelServicio<EstadoCompromisoBecaDto>(
    `/api/v1/becas/${encodeURIComponent(becaId)}/compromiso`,
    "No se pudo consultar el compromiso de la beca."
  )
);

/**
 * Sección «Compromiso» de «Mi beca» (HU-17.2; design «sección Compromiso»): estado, condiciones y, para la titular de
 * una beca Otorgada con el compromiso pendiente, la firma desde el aviso de la franja.
 */
export async function CompromisoBeca({ ctx }: { ctx: ContextoSeccion }) {
  const resultado = await cargarCompromiso(ctx.beca.becaId);
  if (!resultado.ok) {
    // 403 u otro error: el mensaje del sistema, sin condiciones.
    return (
      <SeccionPanel titulo="Compromiso">
        <div id="compromiso" className="pt-4">
          <Aviso tono="peligro">{resultado.mensaje}</Aviso>
        </div>
      </SeccionPanel>
    );
  }

  const dto = resultado.datos;
  const vista = vistaCompromiso(dto, ctx.esTitular);
  if (!vista.aplica) {
    return null;
  }
  return (
    <SeccionPanel titulo="Compromiso">
      <div id="compromiso" className="scroll-mt-24">
        <FilaDato conBorde etiqueta="Estado" valor={<Estado texto={vista.estado.texto} tono={vista.estado.tono} />} />
        {vista.texto && !vista.ofrecerFirma ? (
          <p className="py-4 text-cuerpo text-[var(--color-text-secondary)]">{vista.texto}</p>
        ) : null}
        {vista.mostrarCondiciones && dto.condiciones ? (
          <div className="flex flex-col gap-2 py-4">
            <h3 className="text-etiqueta font-medium text-[var(--color-text-muted)]">
              {vista.estado.tono === "exito" ? "Condiciones que firmaste" : "Condiciones del compromiso"}
            </h3>
            <p className="whitespace-pre-line text-cuerpo text-[var(--color-text-primary)]">{dto.condiciones}</p>
          </div>
        ) : null}
      </div>
    </SeccionPanel>
  );
}

/**
 * Aviso a todo el ancho con la única acción primaria de la vista mientras el compromiso espera la firma (Figma 26:642).
 * Devuelve null si no hay que firmar: `DetalleBeca` muestra el primer aviso que no sea null.
 */
export async function avisoCompromiso(ctx: ContextoSeccion) {
  if (!ctx.esTitular) {
    return null;
  }
  const resultado = await cargarCompromiso(ctx.beca.becaId);
  if (!resultado.ok || !vistaCompromiso(resultado.datos, true).ofrecerFirma) {
    return null;
  }
  return (
    <AvisoFranja
      icono={<FileSignature className="size-5" />}
      texto={AVISO_FIRMA_PENDIENTE}
      accion={<FirmarCompromiso becaId={ctx.beca.becaId} condiciones={resultado.datos.condiciones} />}
    />
  );
}
