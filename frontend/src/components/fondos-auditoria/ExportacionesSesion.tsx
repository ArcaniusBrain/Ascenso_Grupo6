"use client";

import { Download } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import { formatearFechaHoraNegocio } from "@/lib/fondos-auditoria/formato";
import {
  etiquetaEstadoExportacion,
  tonoEstadoExportacion,
  type EstadoExportacionVista,
  type FilaExportacion,
} from "@/lib/fondos-auditoria/exportaciones";

const TONO_AVISO = { PREPARANDO: "info", LISTO: "exito", FALLIDO: "peligro" } as const;

/**
 * Exportaciones de la sesión (design D5 y D6): la más reciente se anuncia en un aviso (`aria-live`) con el mensaje de
 * S6 tal cual; la tabla (tarjetas por debajo de `md`) muestra el estado de cada una y «Descargar» solo cuando está lista.
 */
export function ExportacionesSesion({
  filas,
  columnasExtra = [],
  vacio,
  descargando,
  onDescargar,
}: {
  filas: readonly FilaExportacion[];
  columnasExtra?: ColumnaTabla<FilaExportacion>[];
  vacio: string;
  descargando: string | null;
  onDescargar: (vista: EstadoExportacionVista) => void;
}) {
  const ultima = filas[0];

  const columnas: ColumnaTabla<FilaExportacion>[] = [
    {
      id: "solicitada",
      encabezado: "Solicitada",
      anchoRem: 11,
      celda: (f) => formatearFechaHoraNegocio(f.entrada.solicitadoEnUtc),
    },
    ...columnasExtra,
    { id: "formato", encabezado: "Formato", anchoRem: 6, celda: (f) => f.entrada.formato },
    {
      id: "estado",
      encabezado: "Estado",
      principal: true,
      celda: (f) => (
        <span className="inline-flex flex-col items-end gap-1 md:items-start">
          {f.vista ? (
            <Estado texto={etiquetaEstadoExportacion(f.vista.estado)} tono={tonoEstadoExportacion(f.vista.estado)} />
          ) : (
            <Estado texto="Consultando" tono="neutro" />
          )}
          {f.error ? (
            <span className="text-pequeno font-normal text-[var(--color-text-danger)]">{f.error}</span>
          ) : f.vista ? (
            <span className="text-pequeno font-normal text-[var(--color-text-muted)]">{f.vista.mensaje}</span>
          ) : null}
        </span>
      ),
    },
  ];

  return (
    <div className="flex flex-col gap-4">
      <div aria-live="polite">
        {ultima?.vista && !ultima.error ? (
          <Aviso tono={TONO_AVISO[ultima.vista.estado]}>{ultima.vista.mensaje}</Aviso>
        ) : null}
      </div>

      <TablaResponsive
        titulo="Exportaciones de esta sesión"
        filas={filas}
        claveFila={(f) => f.entrada.exportacionId}
        columnas={columnas}
        vacio={vacio}
        acciones={(f) =>
          f.vista?.estado === "LISTO" && f.vista.rutaArchivo ? (
            <Boton
              variante="secundario"
              icono={<Download className="size-4" aria-hidden="true" />}
              cargando={descargando === f.vista.id}
              onClick={() => f.vista && onDescargar(f.vista)}
            >
              Descargar
            </Boton>
          ) : null
        }
      />
    </div>
  );
}
