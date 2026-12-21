import type { ReactNode } from "react";
import { Estado } from "@/components/ui/Estado";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { presentacionEstado, textoDestinatario, type DesembolsoVista } from "@/lib/desembolsos/estados";
import { formatearFechaCorta, formatearFechaHora, formatearMoneda } from "@/lib/formato";
import type { PagoDesembolsoDto } from "@/lib/contratos/s4-desembolsos";

const ESTADO_PAGO: Record<PagoDesembolsoDto["estado"], string> = {
  Registrado: "Registrado, por confirmar",
  Confirmado: "Confirmado",
  Fallido: "Fallido",
  Devuelto: "Devuelto",
};

function quienYCuando(accion: string, nombre: string | null, fecha: string | null): string | null {
  if (!nombre && !fecha) {
    return null;
  }
  return `${accion}${nombre ? ` por ${nombre}` : ""}${fecha ? ` el ${formatearFechaHora(fecha)}` : ""}.`;
}

/**
 * Detalle de un desembolso (D4): sus pagos con quién y cuándo los registró y confirmó, la marca de fallido o devuelto
 * (tipo, autor y fecha) y la resolución. Al becario no se le muestran los nombres del personal (H8).
 */
export function DetalleDesembolso({
  desembolso,
  mostrarPersonal,
  acciones,
}: {
  desembolso: DesembolsoVista;
  mostrarPersonal: boolean;
  acciones?: ReactNode;
}) {
  const estado = presentacionEstado(desembolso);
  return (
    <div className="flex flex-col gap-4 rounded-[var(--radius-md)] bg-[var(--color-bg-subtle)] px-4 py-4 md:px-6">
      <div>
        <FilaDato etiqueta="Fecha prevista" valor={formatearFechaCorta(desembolso.fechaPrevista)} />
        <FilaDato etiqueta="Monto" valor={formatearMoneda(desembolso.monto, desembolso.moneda)} />
        <FilaDato etiqueta="Destinatario" valor={textoDestinatario(desembolso)} />
        <FilaDato etiqueta="Estado" valor={<Estado texto={estado.texto} tono={estado.tono} />} />
      </div>
      {desembolso.pagos.length === 0 ? (
        <p className="text-cuerpo text-[var(--color-text-secondary)]">Todavía no hay pagos registrados para este desembolso.</p>
      ) : (
        <ol className="flex flex-col gap-3" aria-label="Pagos del desembolso">
          {desembolso.pagos.map((p) => (
            <li key={p.id} className="flex flex-col gap-1 border-t border-[var(--color-border-default)] pt-3 text-cuerpo">
              <p className="font-semibold text-[var(--color-text-primary)]">
                {p.pagoAnteriorId ? "Nuevo pago" : "Pago"} del {formatearFechaCorta(p.fecha)}, {formatearMoneda(p.monto, p.moneda)}, {p.metodo}
              </p>
              <p className="text-[var(--color-text-secondary)]">{ESTADO_PAGO[p.estado]}</p>
              {mostrarPersonal ? (
                <>
                  <p className="text-pequeno text-[var(--color-text-muted)]">{quienYCuando("Registrado", p.registradoPorNombre, p.registradoEnUtc)}</p>
                  {p.confirmadoEnUtc ? (
                    <p className="text-pequeno text-[var(--color-text-muted)]">{quienYCuando("Confirmado", p.confirmadoPorNombre, p.confirmadoEnUtc)}</p>
                  ) : null}
                  {p.tipoIncidencia ? (
                    <p className="text-pequeno text-[var(--color-text-danger)]">
                      {quienYCuando(`Marcado como ${p.tipoIncidencia === "Fallido" ? "fallido" : "devuelto"}`, p.incidenciaRegistradaPorNombre, p.incidenciaRegistradaEnUtc)}
                    </p>
                  ) : null}
                  {p.descripcionResolucion ? (
                    <p className="text-pequeno text-[var(--color-text-muted)]">
                      Resolución: {p.descripcionResolucion} {quienYCuando("Registrada", p.registradoPorNombre, p.registradoEnUtc)}
                    </p>
                  ) : null}
                </>
              ) : p.tipoIncidencia ? (
                <p className="text-pequeno text-[var(--color-text-danger)]">
                  {p.tipoIncidencia === "Fallido" ? "El pago falló" : "El pago fue devuelto"}
                  {p.incidenciaRegistradaEnUtc ? ` (registrado el ${formatearFechaHora(p.incidenciaRegistradaEnUtc)})` : ""}.
                </p>
              ) : null}
            </li>
          ))}
        </ol>
      )}
      {acciones ? <div className="flex flex-wrap justify-end gap-2">{acciones}</div> : null}
    </div>
  );
}
