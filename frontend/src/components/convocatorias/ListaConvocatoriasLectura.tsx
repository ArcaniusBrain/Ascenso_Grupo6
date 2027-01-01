import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";
import type { CicloPostulacionDto } from "@/lib/contratos/s3";
import {
  estadoCicloVisual,
  formatearVentanaUtc4,
  MENSAJE_SIN_CONVOCATORIAS,
} from "@/lib/postulaciones/presentacion";

/**
 * Vista de solo lectura de convocatorias publicadas para Dirección y Comité (D6):
 * evita disparar consultas restringidas de gestión o `/api/v1/postulaciones`.
 */
export function ListaConvocatoriasLectura({
  usuario,
  periodoActual,
  ciclos,
  mensajeLista,
  programas,
  errorInicial,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  ciclos: CicloPostulacionDto[];
  mensajeLista: string | null;
  programas: ProgramaResumenDto[];
  errorInicial: string | null;
}) {
  const nombresPrograma = new Map(programas.map((p) => [p.id, p.nombre]));

  const columnas: ColumnaTabla<CicloPostulacionDto>[] = [
    {
      id: "programa",
      encabezado: "Programa y periodo",
      principal: true,
      celda: (c) => (
        <div className="flex flex-col gap-0.5">
          <span>{nombresPrograma.get(c.programaId) ?? "Programa de beca"}</span>
          <span className="text-pequeno font-normal text-[var(--color-text-muted)]">
            Periodo {c.codigoPeriodo} · {c.criterios.length} criterios · {c.documentos.length} documentos
          </span>
        </div>
      ),
    },
    {
      id: "ventana",
      encabezado: "Ventana (UTC-4)",
      anchoRem: 16,
      celda: (c) => formatearVentanaUtc4(c.fechaApertura, c.fechaCierre),
    },
    {
      id: "cupo",
      encabezado: "Cupo nuevos",
      alineacion: "fin",
      anchoRem: 7.5,
      celda: (c) => c.cupoNuevos,
    },
    {
      id: "estado",
      encabezado: "Estado",
      anchoRem: 8.5,
      celda: (c) => {
        const visual = estadoCicloVisual(c.publicado);
        return <Estado texto={visual.texto} tono={visual.tono} />;
      },
    },
  ];

  return (
    <FranjaEstado
      tono="inicio"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Convocatorias"
      subtitulo="Consulta de solo lectura de convocatorias publicadas (hora UTC-4)."
    >
      <div className="flex flex-col gap-6">
        {errorInicial ? <Aviso tono="alerta">{errorInicial}</Aviso> : null}
        <SeccionPanel titulo="Convocatorias publicadas">
          <TablaResponsive
            titulo="Convocatorias publicadas"
            columnas={columnas}
            filas={ciclos}
            claveFila={(c) => c.id}
            vacio={mensajeLista ?? MENSAJE_SIN_CONVOCATORIAS}
          />
        </SeccionPanel>
      </div>
    </FranjaEstado>
  );
}
