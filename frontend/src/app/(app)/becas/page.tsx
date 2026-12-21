import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { leerSesionServidor } from "@/lib/auth/cookies";
import { extraerUsuarioPublico } from "@/lib/auth/session";
import { cargarListaPeriodosServidor } from "@/lib/bff/periodo";
import { obtenerDelServicio } from "@/lib/bff/servidor";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { SelectorPrograma } from "@/components/becas/SelectorPrograma";
import {
  consultaHistorial,
  criterioListaBecas,
  etiquetaEstadoBeca,
  tonoEstadoBeca,
  unaFilaPorBeca,
} from "@/lib/becas/presentacion";
import { formatearMoneda } from "@/lib/formato";
import type { BecaHistorialItemDto, HistorialBecasResponse } from "@/lib/contratos/s4-becas";
import type { ProgramaResumenDto } from "@/lib/contratos/s2";

export const metadata: Metadata = { title: "Becas" };

export default async function BecasPage({ searchParams }: { searchParams: Promise<{ programa?: string }> }) {
  const sesion = await leerSesionServidor();
  if (!sesion) {
    redirect("/login");
  }
  const usuario = extraerUsuarioPublico(sesion);
  const { programa } = await searchParams;
  const criterio = criterioListaBecas(usuario.roles, sesion, programa ?? null);
  if (criterio.tipo === "redirigir") {
    redirect(criterio.ruta);
  }

  const esTitular = criterio.tipo === "cedula";
  const consulta = consultaHistorial(criterio);
  const [listaPeriodos, historial, programas] = await Promise.all([
    cargarListaPeriodosServidor(),
    consulta
      ? obtenerDelServicio<HistorialBecasResponse>(`/api/v1/becas/historial${consulta}`, "No se pudo consultar las becas.")
      : null,
    esTitular ? null : obtenerDelServicio<ProgramaResumenDto[]>("/api/v1/programas", "No se pudo consultar los programas."),
  ]);

  const becas: BecaHistorialItemDto[] = historial?.ok
    ? unaFilaPorBeca(historial.datos.items, listaPeriodos?.periodoActual ?? null)
    : [];

  // Un becario con una sola beca va directo a «Mi beca» (Figma 09).
  if (esTitular && becas.length === 1) {
    redirect(`/becas/${becas[0].becaId}`);
  }

  const asignados = new Set(usuario.programasAsignados ?? []);
  const opcionesPrograma =
    programas?.ok
      ? programas.datos
          .filter((p) => !usuario.roles.includes("COORDINADOR") || asignados.has(p.id))
          .map((p) => ({ id: p.id, nombre: p.nombre }))
      : [];
  const programaSeleccionado = criterio.tipo === "programa" ? criterio.programaId : null;

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={listaPeriodos?.periodoActual ?? null}
      titulo={esTitular ? "Mis becas" : "Becas"}
      subtitulo={
        esTitular
          ? "Todas tus becas, de la más reciente a la más antigua."
          : "Becas del programa, con su estado y el monto del periodo."
      }
    >
      <div className="flex flex-col gap-8">
        {criterio.tipo === "sinAcceso" ? <Aviso tono="info">{criterio.mensaje}</Aviso> : null}
        {historial && !historial.ok ? <Aviso tono="peligro">{historial.mensaje}</Aviso> : null}
        {programas && !programas.ok ? <Aviso tono="peligro">{programas.mensaje}</Aviso> : null}

        {!esTitular && opcionesPrograma.length > 0 ? (
          <div className="max-w-sm">
            <SelectorPrograma programas={opcionesPrograma} seleccionado={programaSeleccionado} />
          </div>
        ) : null}

        {criterio.tipo === "cedula" || criterio.tipo === "programa" ? (
          <SeccionPanel titulo={esTitular ? "Tus becas" : "Becas del programa"}>
            <TablaResponsive
              titulo="Becas"
              filas={becas}
              claveFila={(b) => b.becaId}
              vacio={esTitular ? "Todavía no tienes becas." : "Este programa todavía no tiene becas."}
              columnas={[
                ...(esTitular
                  ? []
                  : [{ id: "becario", encabezado: "Becario", principal: true, celda: (b: BecaHistorialItemDto) => b.nombrePostulante }]),
                { id: "programa", encabezado: "Programa", principal: esTitular, celda: (b) => b.nombrePrograma },
                { id: "periodo", encabezado: "Periodo", anchoRem: 7, celda: (b) => b.periodo },
                {
                  id: "monto",
                  encabezado: "Monto del periodo",
                  anchoRem: 10,
                  alineacion: "fin",
                  celda: (b) => formatearMoneda(b.montoPeriodo, b.moneda),
                },
                {
                  id: "estado",
                  encabezado: "Estado",
                  anchoRem: 9,
                  celda: (b) => <Estado texto={etiquetaEstadoBeca(b.estado)} tono={tonoEstadoBeca(b.estado)} />,
                },
              ]}
              acciones={(b) => (
                <Link
                  href={`/becas/${b.becaId}`}
                  className="ascenso-focus text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
                >
                  Ver beca
                </Link>
              )}
            />
          </SeccionPanel>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
