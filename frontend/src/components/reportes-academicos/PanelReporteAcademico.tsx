"use client";

import { useEffect, useId, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { llamarApiBff } from "@/lib/bff/client";
import type { ReporteRegistradoDto } from "@/lib/contratos/s5-reportes-academicos";
import {
  SUGERENCIAS_ESTADO_MATRICULA,
  VALORES_VACIOS,
  construirReporte,
  type ValoresReporte,
} from "@/lib/reportes-academicos/formulario";
import { falloDesdeError, reaccionarAError } from "@/lib/reportes-academicos/respuestas";

/**
 * Panel «Reporte académico» (design D3): periodo registrado en S5, promedio con coma o punto, materias y estado de
 * matrícula con las sugerencias de ADR-29. Si falta un dato no se envía (HU-24.1 FA-1); los errores de S5 se muestran
 * tal cual y se conserva lo escrito.
 */
export function PanelReporteAcademico({
  abierto,
  onCerrar,
  onRegistrado,
  becaId,
  periodos,
  titulo,
}: {
  abierto: boolean;
  onCerrar: () => void;
  onRegistrado: (registrado: ReporteRegistradoDto) => void;
  becaId: string;
  periodos: readonly string[];
  titulo: string;
}) {
  const router = useRouter();
  const sugerenciasId = useId();
  const [valores, setValores] = useState<ValoresReporte>(VALORES_VACIOS);
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    if (abierto) {
      setValores({ ...VALORES_VACIOS, codigoPeriodo: periodos[periodos.length - 1] ?? "" });
      setError(null);
    }
  }, [abierto, periodos]);

  function cambiar(campo: keyof ValoresReporte, valor: string) {
    setValores((v) => ({ ...v, [campo]: valor }));
  }

  async function enviar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const resultado = construirReporte(becaId, valores);
    if (!resultado.ok) {
      setError(resultado.mensaje);
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      const registrado = await llamarApiBff<ReporteRegistradoDto>("/api/v1/reportes-academicos", {
        method: "POST",
        body: resultado.cuerpo,
      });
      onRegistrado(registrado);
    } catch (err) {
      const reaccion = reaccionarAError(falloDesdeError(err, "No se pudo registrar el reporte académico."));
      if (reaccion.tipo === "iniciarSesion") {
        router.push("/login");
        return;
      }
      setError(reaccion.mensaje);
    } finally {
      setEnviando(false);
    }
  }

  const formularioId = `${sugerenciasId}-formulario`;

  return (
    <PanelLateral
      abierto={abierto}
      onCerrar={onCerrar}
      titulo={titulo}
      bloquearCierre={enviando}
      pie={
        <div className="flex flex-col-reverse gap-3 sm:flex-row">
          <Boton variante="secundario" anchoCompleto onClick={onCerrar} disabled={enviando}>
            Cancelar
          </Boton>
          <Boton type="submit" form={formularioId} anchoCompleto cargando={enviando}>
            Enviar reporte
          </Boton>
        </div>
      }
    >
      <form id={formularioId} noValidate onSubmit={enviar} className="flex flex-col gap-5">
        <CampoSelect
          etiqueta="Periodo académico"
          opciones={periodos.map((p) => ({ valor: p, etiqueta: p }))}
          placeholder={periodos.length === 0 ? "No hay periodos registrados" : undefined}
          value={valores.codigoPeriodo}
          onChange={(e) => cambiar("codigoPeriodo", e.target.value)}
        />
        <Campo
          etiqueta="Promedio"
          inputMode="decimal"
          autoComplete="off"
          placeholder="16,5"
          value={valores.promedio}
          onChange={(e) => cambiar("promedio", e.target.value)}
        />
        <div className="flex flex-col gap-5 sm:flex-row">
          <Campo
            etiqueta="Materias aprobadas"
            inputMode="numeric"
            autoComplete="off"
            value={valores.materiasAprobadas}
            onChange={(e) => cambiar("materiasAprobadas", e.target.value)}
          />
          <Campo
            etiqueta="Materias reprobadas"
            inputMode="numeric"
            autoComplete="off"
            value={valores.materiasReprobadas}
            onChange={(e) => cambiar("materiasReprobadas", e.target.value)}
          />
        </div>
        <Campo
          etiqueta="Estado de matrícula"
          list={sugerenciasId}
          autoComplete="off"
          maxLength={200}
          value={valores.estadoMatricula}
          onChange={(e) => cambiar("estadoMatricula", e.target.value)}
        />
        <datalist id={sugerenciasId}>
          {SUGERENCIAS_ESTADO_MATRICULA.map((s) => (
            <option key={s} value={s} />
          ))}
        </datalist>
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </form>
    </PanelLateral>
  );
}
