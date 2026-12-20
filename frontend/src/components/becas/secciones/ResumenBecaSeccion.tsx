import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { etiquetaEstadoBeca, textoPeriodo, tonoEstadoBeca } from "@/lib/becas/presentacion";
import { formatearMoneda } from "@/lib/formato";
import type { ContextoSeccion } from "@/lib/becas/secciones";

/** Datos de la beca (HU-17.2, HU-18.1): la base sobre la que cada bloque agrega sus secciones. */
export function ResumenBecaSeccion({ ctx }: { ctx: ContextoSeccion }) {
  const { beca, esTitular, periodoActual } = ctx;
  const periodo = textoPeriodo(beca, periodoActual);
  return (
    <SeccionPanel titulo="Datos de la beca">
      {!esTitular ? <FilaDato conBorde etiqueta="Becario" valor={beca.nombreTitular ?? "Becario sin nombre registrado"} /> : null}
      <FilaDato conBorde etiqueta="Programa" valor={beca.nombrePrograma ?? "Programa sin nombre registrado"} />
      <FilaDato conBorde etiqueta={periodo.startsWith("periodos") ? "Periodos" : "Periodo"} valor={periodo.replace(/^periodos? /, "")} />
      <FilaDato conBorde etiqueta="Estado" valor={<Estado texto={etiquetaEstadoBeca(beca.estado)} tono={tonoEstadoBeca(beca.estado)} />} />
      <FilaDato conBorde etiqueta="Monto aprobado" valor={formatearMoneda(beca.montoAprobado, beca.moneda)} />
      <FilaDato etiqueta={esTitular ? "Recibiste" : "Recibido"} valor={formatearMoneda(beca.montoRecibido, beca.moneda)} />
    </SeccionPanel>
  );
}
