"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { TablaAlertas } from "@/components/reportes-academicos/TablaAlertas";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";
import type {
  AlertaEntregaTardiaDto,
  AlertaMatriculaNoReconocidaDto,
  PlazoReporteDto,
  RegistrarPlazoReporteRequest,
} from "@/lib/contratos/s5-reportes-academicos";
import { interpretarPlazo, rutaPlazo, trasRegistroFallido, type EstadoPlazo } from "@/lib/reportes-academicos/plazos";
import { falloDesdeError, reaccionarAError } from "@/lib/reportes-academicos/respuestas";

/**
 * Bandeja de seguimiento del coordinador (RF-24 · HU-24.1 E3, E7, E8 y HU-24.3; design D4): fecha límite por programa y
 * periodo, alertas de entrega tardía y de matrícula no reconocida. Su único primario es «Registrar fecha límite».
 *
 * Figma 22: las alertas en la columna ancha y «Fecha límite de reportes» en la lateral de 22,5 rem. Cuando los filtros
 * caben a la derecha del título de cada tabla (desde 84 rem), la columna lateral baja lo mismo que miden los filtros para
 * que los bordes de los tres encabezados queden alineados.
 */
export function SeguimientoCoordinadorVista({
  programas,
  periodos,
  periodoInicial,
  alertasTardias,
  alertasMatricula,
}: {
  programas: { id: string; nombre: string }[];
  periodos: string[];
  periodoInicial: string;
  alertasTardias: AlertaEntregaTardiaDto[];
  alertasMatricula: AlertaMatriculaNoReconocidaDto[];
}) {
  return (
    <div className="grid gap-12 lg:grid-cols-[minmax(0,1fr)_22.5rem] lg:gap-16">
      <div className="flex min-w-0 flex-col gap-12">
        <TablaAlertas
          titulo="Alertas de entrega tardía"
          tipo="alertas-entrega-tardia"
          iniciales={alertasTardias}
          programas={programas}
          periodos={periodos}
          vacio="No hay entregas tardías."
        />
        <TablaAlertas
          titulo="Matrícula no reconocida"
          tipo="alertas-matricula-no-reconocida"
          iniciales={alertasMatricula}
          programas={programas}
          periodos={periodos}
          vacio="No hay estados de matrícula sin reconocer."
        />
      </div>
      <div className="min-[84rem]:pt-[2.375rem]">
        <FechaLimite programas={programas} periodos={periodos} periodoInicial={periodoInicial} />
      </div>
    </div>
  );
}

function FechaLimite({
  programas,
  periodos,
  periodoInicial,
}: {
  programas: { id: string; nombre: string }[];
  periodos: string[];
  periodoInicial: string;
}) {
  const router = useRouter();
  const [programaId, setProgramaId] = useState(programas[0]?.id ?? "");
  const [periodo, setPeriodo] = useState(periodoInicial);
  const [estado, setEstado] = useState<EstadoPlazo | null>(null);
  const [fecha, setFecha] = useState("");
  const [errorRegistro, setErrorRegistro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  const consultar = useCallback(async () => {
    if (!programaId || !periodo) {
      setEstado(null);
      return;
    }
    try {
      const datos = await llamarApiBff<PlazoReporteDto>(rutaPlazo(programaId, periodo));
      setEstado(interpretarPlazo({ ok: true, datos }));
    } catch (err) {
      const fallo = falloDesdeError(err, "No se pudo consultar la fecha límite.");
      if (reaccionarAError(fallo).tipo === "iniciarSesion") {
        router.push("/login");
        return;
      }
      setEstado(interpretarPlazo({ ok: false, ...fallo }));
    }
  }, [programaId, periodo, router]);

  useEffect(() => {
    setErrorRegistro(null);
    setFecha("");
    void consultar();
  }, [consultar]);

  async function registrar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setEnviando(true);
    setErrorRegistro(null);
    const cuerpo: RegistrarPlazoReporteRequest = { programaId, codigoPeriodo: periodo || null, fechaLimite: fecha || null };
    try {
      const datos = await llamarApiBff<PlazoReporteDto>("/api/v1/seguimiento/plazos-reporte", { method: "POST", body: cuerpo });
      setEstado(interpretarPlazo({ ok: true, datos }));
    } catch (err) {
      const fallo = falloDesdeError(err, "No se pudo registrar la fecha límite.");
      if (reaccionarAError(fallo).tipo === "iniciarSesion") {
        router.push("/login");
        return;
      }
      const { mensaje, volverAConsultar } = trasRegistroFallido(fallo);
      if (volverAConsultar) {
        await consultar();
      }
      setErrorRegistro(mensaje);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <SeccionPanel titulo="Fecha límite de reportes">
      <div className="flex flex-col gap-4 pt-2 pb-4">
        <CampoSelect
          etiqueta="Programa"
          opciones={programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }))}
          value={programaId}
          onChange={(e) => setProgramaId(e.target.value)}
        />
        <CampoSelect
          etiqueta="Periodo académico"
          placeholder={periodos.length === 0 ? "No hay periodos registrados" : undefined}
          opciones={periodos.map((p) => ({ valor: p, etiqueta: p }))}
          value={periodo}
          onChange={(e) => setPeriodo(e.target.value)}
        />
      </div>

      {estado?.tipo === "registrado" ? (
        <FilaDato etiqueta="Fecha límite" valor={estado.texto} />
      ) : estado?.tipo === "sinPlazo" ? (
        <form onSubmit={registrar} noValidate className="flex flex-col gap-4">
          <Aviso tono="info">{estado.mensaje}</Aviso>
          <CampoFecha etiqueta="Fecha límite" value={fecha} onChange={(e) => setFecha(e.target.value)} />
          <Boton type="submit" cargando={enviando} anchoCompleto>
            Registrar fecha límite
          </Boton>
          <p className="text-pequeno text-[var(--color-text-muted)]">Los reportes se reciben hasta las 23:59 (UTC-4) de ese día.</p>
        </form>
      ) : estado?.tipo === "error" ? (
        <Aviso tono="peligro">{estado.mensaje}</Aviso>
      ) : null}

      {errorRegistro ? (
        <Aviso tono="peligro" className="mt-4">
          {errorRegistro}
        </Aviso>
      ) : null}
    </SeccionPanel>
  );
}
