import { Estado } from "@/components/ui/Estado";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import type { ReporteAcademicoDto } from "@/lib/contratos/s5-reportes-academicos";
import { filasReportes, type FilaReporte } from "@/lib/reportes-academicos/presentacion";

/**
 * Reportes académicos de una beca (HU-24.1, HU-24.2, HU-24.3): periodo, entrega en UTC-4, origen, datos y si fue
 * tardío. Sin acciones de fila: ningún reporte se edita ni se elimina (HU-24.2 E5).
 */
export function TablaReportesAcademicos({ reportes }: { reportes: readonly ReporteAcademicoDto[] }) {
  return (
    <TablaResponsive<FilaReporte>
      titulo="Reportes entregados"
      filas={filasReportes(reportes)}
      claveFila={(f) => f.id}
      vacio="Todavía no hay reportes académicos de esta beca."
      columnas={[
        { id: "periodo", encabezado: "Periodo", celda: (f) => f.periodo, principal: true },
        { id: "entregado", encabezado: "Entregado (UTC-4)", celda: (f) => f.entregado, anchoRem: 11 },
        { id: "origen", encabezado: "Origen", celda: (f) => f.origen, anchoRem: 14 },
        { id: "promedio", encabezado: "Promedio", celda: (f) => f.promedio, alineacion: "fin", anchoRem: 6 },
        { id: "aprobadas", encabezado: "Aprobadas", celda: (f) => f.aprobadas, alineacion: "fin", anchoRem: 6 },
        { id: "reprobadas", encabezado: "Reprobadas", celda: (f) => f.reprobadas, alineacion: "fin", anchoRem: 6 },
        { id: "matricula", encabezado: "Matrícula", celda: (f) => f.estadoMatricula, anchoRem: 9 },
        { id: "estado", encabezado: "Estado", celda: (f) => <Estado texto={f.estado.texto} tono={f.estado.tono} />, anchoRem: 9 },
      ]}
    />
  );
}
