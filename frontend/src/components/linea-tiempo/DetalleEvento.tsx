import type { ReactNode } from "react";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import type { EventoLineaTiempoDto } from "@/lib/contratos/s6-linea-tiempo";
import { camposDetalle } from "@/lib/linea-tiempo/campos";
import { fechaConHora } from "@/lib/linea-tiempo/fechas";
import { filaEstado, textoActor, tituloJustificacion } from "@/lib/linea-tiempo/presentacion";

/** Un texto largo (motivo o justificación) va debajo de su nombre, no alineado a la derecha como un dato corto. */
function BloqueTexto({ etiqueta, children }: { etiqueta: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-1 border-b border-[var(--color-border-default)] py-4 text-cuerpo">
      <span className="text-[var(--color-text-secondary)]">{etiqueta}</span>
      <div className="whitespace-pre-line text-[var(--color-text-primary)]">{children}</div>
    </div>
  );
}

/**
 * Detalle de un evento de la línea de tiempo (design D5): fecha y tipo, cambio de estado, motivo o justificación,
 * quién lo registró y los campos del detalle con nombres legibles. Muestra solo lo que S6 envió para la audiencia y
 * no ofrece ninguna acción (HU-28.1 Escenario 3).
 */
export function DetalleEvento({ evento }: { evento: EventoLineaTiempoDto }) {
  const estado = filaEstado(evento);
  const campos = camposDetalle(evento.detalle);

  return (
    <SeccionPanel titulo="Detalle del evento">
      <FilaDato conBorde etiqueta="Tipo" valor={evento.etiqueta} />
      <FilaDato conBorde etiqueta="Fecha" valor={<time dateTime={evento.ocurridoEn}>{fechaConHora(evento.ocurridoEn)}</time>} />
      {estado?.anterior ? (
        <FilaDato
          conBorde
          etiqueta={estado.etiqueta.replace("Estado", "Estado anterior")}
          valor={<Estado texto={estado.anterior.texto} tono={estado.anterior.tono} />}
        />
      ) : null}
      {estado ? (
        <FilaDato conBorde etiqueta={estado.etiqueta} valor={<Estado texto={estado.nuevo.texto} tono={estado.nuevo.tono} />} />
      ) : null}
      {evento.justificacion ? <BloqueTexto etiqueta={tituloJustificacion(evento)}>{evento.justificacion}</BloqueTexto> : null}
      {evento.actorRol ? <FilaDato conBorde etiqueta="Registrado por" valor={textoActor(evento.actorRol)} /> : null}
      {campos.map((campo) =>
        campo.lista && campo.lista.length > 1 ? (
          <BloqueTexto key={campo.clave} etiqueta={campo.etiqueta}>
            <ul className="list-disc pl-5">
              {campo.lista.map((item, i) => (
                <li key={i}>{item}</li>
              ))}
            </ul>
          </BloqueTexto>
        ) : campo.valor.length > 60 ? (
          <BloqueTexto key={campo.clave} etiqueta={campo.etiqueta}>
            {campo.valor}
          </BloqueTexto>
        ) : (
          <FilaDato key={campo.clave} conBorde etiqueta={campo.etiqueta} valor={campo.valor} />
        )
      )}
    </SeccionPanel>
  );
}
