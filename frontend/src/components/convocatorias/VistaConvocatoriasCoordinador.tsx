"use client";

import { useMemo, useState } from "react";
import { CalendarClock, Plus } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoSelect, type OpcionSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import { FormularioCiclo, type OpcionPrograma } from "@/components/convocatorias/FormularioCiclo";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import type { UniversidadResumenDto } from "@/lib/contratos/s2";
import {
  consultarVentanaCicloBff,
  publicarCicloBff,
  type CicloPostulacionDto,
  type VentanaCicloDto,
} from "@/lib/contratos/s3";
import { formatearFechaCorta } from "@/lib/formato";
import {
  estadoCicloVisual,
  formatearVentanaUtc4,
  MENSAJE_SIN_CICLOS_COORDINADOR,
  puedeEditarOPublicarCiclo,
  resumirCriterio,
} from "@/lib/postulaciones/presentacion";

export function VistaConvocatoriasCoordinador({
  usuario,
  periodoActual,
  ciclosIniciales,
  programas,
  periodos,
  universidades,
  errorInicial,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  ciclosIniciales: CicloPostulacionDto[];
  programas: OpcionPrograma[];
  periodos: string[];
  universidades: UniversidadResumenDto[];
  errorInicial: string | null;
}) {
  const [ciclos, setCiclos] = useState<CicloPostulacionDto[]>(ciclosIniciales);
  const [filtroPrograma, setFiltroPrograma] = useState("");
  const [panelFormularioAbierto, setPanelFormularioAbierto] = useState(false);
  const [cicloEnEdicion, setCicloEnEdicion] = useState<CicloPostulacionDto | null>(null);
  const [publicandoId, setPublicandoId] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<{ tono: "exito" | "peligro"; texto: string } | null>(null);

  // Panel de consulta de ventana UTC-4 y corte por universidad
  const [cicloVentana, setCicloVentana] = useState<CicloPostulacionDto | null>(null);
  const [universidadVentanaId, setUniversidadVentanaId] = useState("");
  const [ventanaResultado, setVentanaResultado] = useState<VentanaCicloDto | null>(null);
  const [cargandoVentana, setCargandoVentana] = useState(false);
  const [errorVentana, setErrorVentana] = useState<string | null>(null);

  const nombresPrograma = useMemo(
    () => new Map(programas.map((p) => [p.id, p.nombre])),
    [programas]
  );

  const ciclosFiltrados = useMemo(
    () => (filtroPrograma ? ciclos.filter((c) => c.programaId === filtroPrograma) : ciclos),
    [ciclos, filtroPrograma]
  );

  const opcionesPrograma: OpcionSelect[] = programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }));
  const opcionesUniversidad: OpcionSelect[] = universidades.map((u) => ({ valor: u.id, etiqueta: u.nombre }));

  function abrirNuevoCiclo() {
    setCicloEnEdicion(null);
    setPanelFormularioAbierto(true);
  }

  function abrirEdicion(ciclo: CicloPostulacionDto) {
    setCicloEnEdicion(ciclo);
    setPanelFormularioAbierto(true);
  }

  function manejarGuardado(guardado: CicloPostulacionDto) {
    setCiclos((prev) => {
      const existe = prev.some((c) => c.id === guardado.id);
      return existe ? prev.map((c) => (c.id === guardado.id ? guardado : c)) : [guardado, ...prev];
    });
    setPanelFormularioAbierto(false);
    setCicloEnEdicion(null);
    setMensaje({
      tono: "exito",
      texto: cicloEnEdicion
        ? "Ciclo actualizado en borrador."
        : "Ciclo creado en borrador. Publícalo cuando esté listo para recibir postulaciones.",
    });
  }

  async function manejarPublicar(ciclo: CicloPostulacionDto) {
    setPublicandoId(ciclo.id);
    setMensaje(null);
    try {
      const publicado = await publicarCicloBff(ciclo.id);
      setCiclos((prev) => prev.map((c) => (c.id === publicado.id ? publicado : c)));
      setMensaje({ tono: "exito", texto: "Convocatoria publicada correctamente." });
    } catch (err) {
      setMensaje({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : "No se pudo publicar el ciclo.",
      });
    } finally {
      setPublicandoId(null);
    }
  }

  async function consultarVentana(ciclo: CicloPostulacionDto, universidadId: string) {
    setCargandoVentana(true);
    setErrorVentana(null);
    try {
      const res = await consultarVentanaCicloBff(ciclo.id, universidadId || null);
      setVentanaResultado(res);
    } catch (err) {
      setVentanaResultado(null);
      setErrorVentana(err instanceof ErrorApiAscenso ? err.message : "No se pudo consultar la ventana.");
    } finally {
      setCargandoVentana(false);
    }
  }

  function abrirConsultaVentana(ciclo: CicloPostulacionDto) {
    setCicloVentana(ciclo);
    setUniversidadVentanaId("");
    setVentanaResultado(null);
    void consultarVentana(ciclo, "");
  }

  const columnas: ColumnaTabla<CicloPostulacionDto>[] = [
    {
      id: "programa",
      encabezado: "Programa y periodo",
      principal: true,
      celda: (c) => (
        <div className="flex flex-col gap-0.5">
          <span>{nombresPrograma.get(c.programaId) ?? "Programa asignado"}</span>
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
      subtitulo="Configura, edita y publica ciclos de postulación de tus programas asignados (hora UTC-4)."
      acciones={
        <Boton
          variante="primarioSobreColor"
          onClick={abrirNuevoCiclo}
          icono={<Plus className="size-4" aria-hidden="true" />}
        >
          Nuevo ciclo
        </Boton>
      }
    >
      <div className="flex flex-col gap-8">
        {errorInicial ? <Aviso tono="alerta">{errorInicial}</Aviso> : null}
        {mensaje ? <Aviso tono={mensaje.tono}>{mensaje.texto}</Aviso> : null}

        <SeccionPanel
          titulo="Ciclos de tus programas"
          accion={
            programas.length > 1 ? (
              <div className="w-full sm:w-[16rem]">
                <CampoSelect
                  etiqueta="Filtrar por programa"
                  placeholder="Todos mis programas"
                  opciones={opcionesPrograma}
                  value={filtroPrograma}
                  onChange={(e) => setFiltroPrograma(e.target.value)}
                />
              </div>
            ) : null
          }
        >
          <TablaResponsive
            titulo="Ciclos de postulación"
            columnas={columnas}
            filas={ciclosFiltrados}
            claveFila={(c) => c.id}
            vacio={MENSAJE_SIN_CICLOS_COORDINADOR}
            anchoAccionesRem={16}
            acciones={(c) => (
              <div className="flex flex-wrap justify-end gap-2">
                {puedeEditarOPublicarCiclo(c) ? (
                  <>
                    <Boton variante="secundario" onClick={() => abrirEdicion(c)}>
                      Editar
                    </Boton>
                    <Boton
                      variante="terciario"
                      cargando={publicandoId === c.id}
                      onClick={() => void manejarPublicar(c)}
                    >
                      Publicar
                    </Boton>
                  </>
                ) : null}
                <Boton
                  variante="terciario"
                  onClick={() => abrirConsultaVentana(c)}
                  icono={<CalendarClock className="size-4" aria-hidden="true" />}
                >
                  Ventana
                </Boton>
              </div>
            )}
          />
        </SeccionPanel>
      </div>

      <FormularioCiclo
        abierto={panelFormularioAbierto}
        cicloInicial={cicloEnEdicion}
        programas={programas}
        periodos={periodos}
        periodoActual={periodoActual}
        onCerrar={() => setPanelFormularioAbierto(false)}
        onGuardado={manejarGuardado}
      />

      <PanelLateral
        abierto={Boolean(cicloVentana)}
        onCerrar={() => setCicloVentana(null)}
        antetitulo="Ventana efectiva · UTC-4"
        titulo={cicloVentana ? nombresPrograma.get(cicloVentana.programaId) ?? "Ciclo" : "Ventana"}
        descripcion={
          cicloVentana
            ? `Periodo ${cicloVentana.codigoPeriodo} · ${formatearVentanaUtc4(
                cicloVentana.fechaApertura,
                cicloVentana.fechaCierre
              )}`
            : undefined
        }
      >
        {cicloVentana ? (
          <div className="flex flex-col gap-6">
            <CampoSelect
              etiqueta="Verificar corte por universidad (opcional)"
              placeholder="Ventana común sin universidad"
              opciones={opcionesUniversidad}
              value={universidadVentanaId}
              onChange={(e) => {
                const valor = e.target.value;
                setUniversidadVentanaId(valor);
                void consultarVentana(cicloVentana, valor);
              }}
              disabled={cargandoVentana}
            />

            {errorVentana ? <Aviso tono="peligro">{errorVentana}</Aviso> : null}

            {ventanaResultado ? (
              <div className="flex flex-col gap-3">
                <Aviso tono={ventanaResultado.admitePostulaciones ? "exito" : "alerta"}>
                  {ventanaResultado.mensaje ??
                    (ventanaResultado.admitePostulaciones
                      ? "La ventana está abierta y admite postulaciones."
                      : "La ventana no admite postulaciones en este momento.")}
                </Aviso>
                <FilaDato
                  etiqueta="Apertura (UTC-4)"
                  valor={formatearFechaCorta(ventanaResultado.fechaApertura)}
                  conBorde
                  compacta
                />
                <FilaDato
                  etiqueta="Cierre (23:59 UTC-4)"
                  valor={formatearFechaCorta(ventanaResultado.fechaCierre)}
                  conBorde
                  compacta
                />
                <FilaDato
                  etiqueta="Inicio inscripciones universidad"
                  valor={
                    ventanaResultado.inicioInscripcionesUniversidad
                      ? formatearFechaCorta(ventanaResultado.inicioInscripcionesUniversidad)
                      : "No registrado (aplica ventana común)"
                  }
                  conBorde
                  compacta
                />
              </div>
            ) : null}

            <div className="flex flex-col gap-2 border-t border-[var(--color-border-default)] pt-4">
              <h3 className="font-display text-h3 font-semibold text-[var(--color-text-primary)]">
                Criterios y documentos del ciclo
              </h3>
              {cicloVentana.criterios.length > 0 ? (
                <ul className="list-disc pl-5 text-cuerpo text-[var(--color-text-secondary)]">
                  {cicloVentana.criterios.map((cr, idx) => (
                    <li key={`cr-${idx}`}>{resumirCriterio(cr)}</li>
                  ))}
                </ul>
              ) : (
                <p className="text-pequeno text-[var(--color-text-muted)]">Sin criterios adicionales.</p>
              )}
              {cicloVentana.documentos.length > 0 ? (
                <ul className="mt-2 list-disc pl-5 text-cuerpo text-[var(--color-text-secondary)]">
                  {cicloVentana.documentos.map((doc, idx) => (
                    <li key={`doc-${idx}`}>
                      {doc.nombre} ({doc.obligatorio ? "Obligatorio" : "Opcional"})
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-pequeno text-[var(--color-text-muted)]">Sin documentos configurados.</p>
              )}
            </div>
          </div>
        ) : null}
      </PanelLateral>
    </FranjaEstado>
  );
}
