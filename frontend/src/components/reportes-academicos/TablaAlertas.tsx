"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { Aviso } from "@/components/ui/Aviso";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { llamarApiBff } from "@/lib/bff/client";
import type { AlertaEntregaTardiaDto, AlertaMatriculaNoReconocidaDto } from "@/lib/contratos/s5-reportes-academicos";
import { rutaAlertas } from "@/lib/reportes-academicos/plazos";
import { filasAlertas, type FilaAlerta } from "@/lib/reportes-academicos/presentacion";
import { falloDesdeError, reaccionarAError } from "@/lib/reportes-academicos/respuestas";

type Alerta = AlertaEntregaTardiaDto | AlertaMatriculaNoReconocidaDto;

/** Enlace con el aspecto del botón secundario (Figma 02 · Componentes). */
export const CLASE_ENLACE_SECUNDARIO =
  "ascenso-focus inline-flex h-11 items-center justify-center rounded-[var(--radius-md)] border border-[var(--color-border-strong)] bg-[var(--color-bg-surface)] px-4 text-cuerpo font-semibold whitespace-nowrap text-[var(--color-text-primary)] hover:bg-[var(--color-bg-subtle)]";

/**
 * Alertas del coordinador con filtros opcionales de programa y periodo (HU-24.1 E3, HU-24.3). El mensaje de S5 va tal
 * cual; la alerta solo informa y lleva a la beca con «Ver beca». Un 403 se muestra sin alertas.
 */
export function TablaAlertas({
  titulo,
  tipo,
  iniciales,
  programas,
  periodos,
  vacio,
}: {
  titulo: string;
  tipo: "alertas-entrega-tardia" | "alertas-matricula-no-reconocida";
  iniciales: Alerta[];
  programas: { id: string; nombre: string }[];
  periodos: readonly string[];
  vacio: string;
}) {
  const router = useRouter();
  const [programaId, setProgramaId] = useState("");
  const [periodo, setPeriodo] = useState("");
  const [alertas, setAlertas] = useState<Alerta[]>(iniciales);
  const [error, setError] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);
  const primera = useRef(true);

  useEffect(() => {
    // La primera carga llega del servidor; solo se vuelve a consultar al cambiar un filtro.
    if (primera.current) {
      primera.current = false;
      return;
    }
    let vigente = true;
    setCargando(true);
    llamarApiBff<Alerta[]>(rutaAlertas(tipo, { programaId, periodo }))
      .then((datos) => {
        if (vigente) {
          setAlertas(datos);
          setError(null);
        }
      })
      .catch((err: unknown) => {
        if (!vigente) {
          return;
        }
        const reaccion = reaccionarAError(falloDesdeError(err, "No se pudieron consultar las alertas."));
        if (reaccion.tipo === "iniciarSesion") {
          router.push("/login");
          return;
        }
        setAlertas([]);
        setError(reaccion.mensaje);
      })
      .finally(() => {
        if (vigente) {
          setCargando(false);
        }
      });
    return () => {
      vigente = false;
    };
  }, [tipo, programaId, periodo, router]);

  const nombres = new Map(programas.map((p) => [p.id, p.nombre]));

  return (
    <SeccionPanel titulo={titulo}>
      <div className="flex flex-col gap-4 py-4 sm:flex-row">
        <CampoSelect
          etiqueta="Programa"
          placeholder="Todos mis programas"
          opciones={programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }))}
          value={programaId}
          onChange={(e) => setProgramaId(e.target.value)}
        />
        <CampoSelect
          etiqueta="Periodo"
          placeholder="Todos los periodos"
          opciones={periodos.map((p) => ({ valor: p, etiqueta: p }))}
          value={periodo}
          onChange={(e) => setPeriodo(e.target.value)}
        />
      </div>
      {error ? (
        <Aviso tono="peligro">{error}</Aviso>
      ) : (
        <div aria-busy={cargando} className={cargando ? "opacity-60" : undefined}>
          <TablaResponsive<FilaAlerta>
            titulo={titulo}
            filas={filasAlertas(alertas, nombres)}
            claveFila={(f) => f.id}
            vacio={vacio}
            columnas={[
              { id: "mensaje", encabezado: "Alerta", celda: (f) => f.mensaje, principal: true },
              { id: "programa", encabezado: "Programa", celda: (f) => f.programa, anchoRem: 12 },
              { id: "entregado", encabezado: "Entregado (UTC-4)", celda: (f) => f.entregado, anchoRem: 11 },
            ]}
            acciones={(f) => (
              <Link href={f.enlaceBeca} className={CLASE_ENLACE_SECUNDARIO}>
                Ver beca
              </Link>
            )}
          />
        </div>
      )}
    </SeccionPanel>
  );
}
