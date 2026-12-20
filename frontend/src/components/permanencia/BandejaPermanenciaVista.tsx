import Link from "next/link";
import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { FiltroProgramaPermanencia } from "@/components/permanencia/FiltroProgramaPermanencia";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import type { FilaConsecuencia, FilaReporte, ModeloBandeja, OpcionPrograma } from "@/lib/permanencia/bandeja";

const CLASE_ENLACE = "ascenso-focus text-etiqueta font-semibold whitespace-nowrap text-[var(--color-text-brand)] hover:underline";

/**
 * Bandeja «Permanencia» del coordinador (RF-25; design §2 y §5): «Reportes por evaluar» (HU-25.1 paso 4) y
 * «Consecuencias por aplicar» (HU-25.2 pasos 1 y 2). Una superficie por idea, acciones por fila y sin botón primario.
 */
export function BandejaPermanenciaVista({
  modelo,
  opciones,
  programaSeleccionado,
}: {
  modelo: ModeloBandeja;
  opciones: OpcionPrograma[];
  programaSeleccionado: string | null;
}) {
  if (modelo.tipo === "accesoDenegado") {
    return <Aviso tono="info">{modelo.mensaje}</Aviso>;
  }

  return (
    <div className="flex flex-col gap-12">
      {opciones.length > 1 ? (
        <div className="max-w-sm">
          <FiltroProgramaPermanencia opciones={opciones} seleccionado={programaSeleccionado} />
        </div>
      ) : null}

      <SeccionPanel titulo="Reportes por evaluar">
        {modelo.errorReportes ? (
          <Aviso tono="peligro" className="mt-4">
            {modelo.errorReportes}
          </Aviso>
        ) : (
          <TablaResponsive<FilaReporte>
            titulo="Reportes por evaluar"
            filas={modelo.reportes}
            claveFila={(f) => f.reporteId}
            vacio={modelo.vacioReportes}
            columnas={[
              { id: "becario", encabezado: "Becario", principal: true, celda: (f) => f.becario },
              { id: "programa", encabezado: "Programa", anchoRem: 12, celda: (f) => f.programa },
              { id: "periodo", encabezado: "Periodo", anchoRem: 6, celda: (f) => f.periodo },
              { id: "via", encabezado: "Vía", anchoRem: 11, celda: (f) => f.via },
              {
                id: "entregado",
                encabezado: "Entregado",
                anchoRem: 12,
                celda: (f) => (
                  <span className="inline-flex flex-wrap items-center justify-end gap-2 md:justify-start">
                    <span>{f.entregado}</span>
                    {f.tardio ? <Estado texto="Entrega tardía" tono="alerta" /> : null}
                  </span>
                ),
              },
            ]}
            acciones={(f) => (
              <Link href={f.href} className={CLASE_ENLACE}>
                Evaluar
              </Link>
            )}
          />
        )}
      </SeccionPanel>

      <SeccionPanel titulo="Consecuencias por aplicar">
        {modelo.errorConsecuencias ? (
          <Aviso tono="peligro" className="mt-4">
            {modelo.errorConsecuencias}
          </Aviso>
        ) : (
          <TablaResponsive<FilaConsecuencia>
            titulo="Consecuencias por aplicar"
            filas={modelo.consecuencias}
            claveFila={(f) => f.clave}
            vacio={modelo.vacioConsecuencias}
            columnas={[
              { id: "becario", encabezado: "Becario", principal: true, celda: (f) => f.becario },
              { id: "programa", encabezado: "Programa", anchoRem: 12, celda: (f) => f.programa },
              { id: "periodo", encabezado: "Periodo", anchoRem: 6, celda: (f) => f.periodo },
              { id: "condicion", encabezado: "Condición incumplida", anchoRem: 14, celda: (f) => f.condicion },
              {
                id: "estado",
                encabezado: "Estado de la beca",
                anchoRem: 10,
                celda: (f) => <Estado texto={etiquetaEstadoBeca(f.estadoBeca)} tono={tonoEstadoBeca(f.estadoBeca)} />,
              },
            ]}
            acciones={(f) => (
              <Link href={f.href} className={CLASE_ENLACE}>
                Aplicar consecuencia
              </Link>
            )}
          />
        )}
      </SeccionPanel>
    </div>
  );
}
