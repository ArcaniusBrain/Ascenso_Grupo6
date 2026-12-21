"use client";

import { useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { PanelAccionDesembolso, type AccionPanel } from "@/components/desembolsos/PanelAccionDesembolso";
import {
  ETIQUETA_ACCION,
  accionDeFila,
  desdeBandeja,
  presentacionEstado,
  type DesembolsoVista,
} from "@/lib/desembolsos/estados";
import { formatearFechaCorta, formatearMoneda } from "@/lib/formato";
import type { DesembolsoBandejaDto } from "@/lib/contratos/s4-desembolsos";

/**
 * Tabla de la bandeja de Finanzas (Figma 10, nodo 29:683): Becario, Programa, Fecha prevista, Monto, Destinatario y
 * Estado, con una acción secundaria por fila según su estado y el panel «Confirmar desembolso» con código.
 */
export function BandejaDesembolsosVista({ filas, textoVacio }: { filas: DesembolsoBandejaDto[]; textoVacio: string }) {
  const router = useRouter();
  const [accion, setAccion] = useState<{ tipo: AccionPanel; desembolso: DesembolsoVista } | null>(null);
  const vistas = filas.map(desdeBandeja);

  return (
    <>
      <TablaResponsive<DesembolsoVista>
        titulo="Desembolsos"
        filas={vistas}
        claveFila={(d) => d.id}
        vacio={textoVacio}
        columnas={[
          { id: "becario", encabezado: "Becario", principal: true, celda: (d) => d.becarioNombre },
          { id: "programa", encabezado: "Programa", anchoRem: 10.5, celda: (d) => d.programaNombre },
          { id: "fecha", encabezado: "Fecha prevista", anchoRem: 7.5, celda: (d) => formatearFechaCorta(d.fechaPrevista) },
          {
            id: "monto",
            encabezado: "Monto",
            anchoRem: 6,
            celda: (d) => <span className="font-semibold text-[var(--color-text-primary)]">{formatearMoneda(d.monto, d.moneda)}</span>,
          },
          {
            id: "destinatario",
            encabezado: "Destinatario",
            anchoRem: 8,
            celda: (d) => (d.destinatario === "Universidad" ? d.destinatarioNombre : "Becario"),
          },
          {
            id: "estado",
            encabezado: "Estado",
            anchoRem: 10.5,
            celda: (d) => {
              const e = presentacionEstado(d);
              return <Estado texto={e.texto} tono={e.tono} />;
            },
          },
        ]}
        acciones={(d) => {
          const tipo = accionDeFila(d);
          return tipo === "detalle" ? (
            <Link
              href={`/becas/${encodeURIComponent(d.becaId)}?pestana=desembolsos`}
              className="ascenso-focus inline-flex h-11 items-center rounded-[var(--radius-md)] px-4 text-cuerpo font-semibold text-[var(--color-text-brand)] hover:bg-[var(--color-bg-brand-soft)]"
            >
              {ETIQUETA_ACCION.detalle}
            </Link>
          ) : (
            <Boton variante="secundario" onClick={() => setAccion({ tipo, desembolso: d })}>
              {ETIQUETA_ACCION[tipo]}
            </Boton>
          );
        }}
      />
      <PanelAccionDesembolso
        accion={accion?.tipo ?? null}
        desembolso={accion?.desembolso ?? null}
        onCerrar={() => setAccion(null)}
        onTerminado={() => router.refresh()}
      />
    </>
  );
}
