import { Estado } from "@/components/ui/Estado";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { PostulacionRetiradaResumenDto } from "@/lib/contratos/s3";
import {
  etiquetaMotivoRetiro,
  formatearMarcaTiempoUtc4,
  identificadorCortoPostulante,
  MENSAJE_SIN_RETIROS,
} from "@/lib/postulaciones/presentacion";

export function ListaRetirosCiclo({
  retiros,
  mensajeVacio,
}: {
  retiros: PostulacionRetiradaResumenDto[];
  mensajeVacio: string | null;
}) {
  const columnas: ColumnaTabla<PostulacionRetiradaResumenDto>[] = [
    {
      id: "postulante",
      encabezado: "Postulante",
      principal: true,
      celda: (r) => (
        <div className="flex flex-col gap-0.5">
          <span>{identificadorCortoPostulante(r.postulanteId)}</span>
          <span className="text-pequeno font-normal text-[var(--color-text-muted)]">
            Periodo {r.codigoPeriodo}
          </span>
        </div>
      ),
    },
    {
      id: "fecha",
      encabezado: "Fecha de retiro (UTC-4)",
      anchoRem: 14,
      celda: (r) => formatearMarcaTiempoUtc4(r.fechaRetiroUtc),
    },
    {
      id: "motivo",
      encabezado: "Motivo",
      anchoRem: 11,
      celda: (r) => <Estado texto={etiquetaMotivoRetiro(r.motivoRetiro)} tono="neutro" />,
    },
    {
      id: "justificacion",
      encabezado: "Observación",
      celda: (r) => r.justificacionRetiro ?? "—",
    },
  ];

  return (
    <TablaResponsive
      titulo="Postulaciones retiradas del ciclo"
      columnas={columnas}
      filas={retiros}
      claveFila={(r) => r.id}
      vacio={mensajeVacio ?? MENSAJE_SIN_RETIROS}
    />
  );
}
