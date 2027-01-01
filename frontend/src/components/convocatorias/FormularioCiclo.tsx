"use client";

import { useEffect, useState, type FormEvent } from "react";
import { Plus, Trash2 } from "lucide-react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { CampoSelect, type OpcionSelect } from "@/components/ui/CampoSelect";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { ErrorApiAscenso } from "@/lib/bff/client";
import {
  actualizarCicloBff,
  crearCicloBff,
  type CicloPostulacionDto,
  type CriterioElegibilidadDto,
  type DocumentoRequeridoDto,
  type OperadorCriterio,
  type TipoCriterioElegibilidad,
} from "@/lib/contratos/s3";
import { validarFormularioCiclo } from "@/lib/postulaciones/presentacion";

const OPCIONES_TIPO_CRITERIO: OpcionSelect[] = [
  { valor: "PROMEDIO_MINIMO", etiqueta: "Promedio mínimo" },
  { valor: "CARRERA_ESPECIFICA", etiqueta: "Carrera específica" },
  { valor: "UMBRAL_INGRESO", etiqueta: "Umbral de ingreso" },
];

const OPCIONES_OPERADOR: OpcionSelect[] = [
  { valor: "MAYOR_O_IGUAL", etiqueta: "Mayor o igual (≥)" },
  { valor: "MENOR_O_IGUAL", etiqueta: "Menor o igual (≤)" },
  { valor: "IGUAL", etiqueta: "Igual (=)" },
  { valor: "EN_LISTA", etiqueta: "En lista" },
];

export interface OpcionPrograma {
  id: string;
  nombre: string;
}

export function FormularioCiclo({
  abierto,
  cicloInicial,
  programas,
  periodos,
  periodoActual,
  onCerrar,
  onGuardado,
}: {
  abierto: boolean;
  cicloInicial: CicloPostulacionDto | null;
  programas: OpcionPrograma[];
  periodos: string[];
  periodoActual: string | null;
  onCerrar: () => void;
  onGuardado: (ciclo: CicloPostulacionDto) => void;
}) {
  const esEdicion = Boolean(cicloInicial);
  const [programaId, setProgramaId] = useState("");
  const [codigoPeriodo, setCodigoPeriodo] = useState("");
  const [fechaApertura, setFechaApertura] = useState("");
  const [fechaCierre, setFechaCierre] = useState("");
  const [cupoNuevos, setCupoNuevos] = useState("");
  const [criterios, setCriterios] = useState<CriterioElegibilidadDto[]>([]);
  const [documentos, setDocumentos] = useState<DocumentoRequeridoDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);

  useEffect(() => {
    if (!abierto) {
      return;
    }
    setError(null);
    if (cicloInicial) {
      setProgramaId(cicloInicial.programaId);
      setCodigoPeriodo(cicloInicial.codigoPeriodo);
      setFechaApertura(cicloInicial.fechaApertura);
      setFechaCierre(cicloInicial.fechaCierre);
      setCupoNuevos(String(cicloInicial.cupoNuevos));
      setCriterios(cicloInicial.criterios.map((c) => ({ ...c })));
      setDocumentos(cicloInicial.documentos.map((d) => ({ ...d })));
    } else {
      setProgramaId(programas.length === 1 ? programas[0].id : "");
      setCodigoPeriodo(periodoActual ?? periodos[0] ?? "");
      setFechaApertura("");
      setFechaCierre("");
      setCupoNuevos("");
      setCriterios([]);
      setDocumentos([]);
    }
  }, [abierto, cicloInicial, programas, periodos, periodoActual]);

  function agregarCriterio() {
    setCriterios((prev) => [
      ...prev,
      { tipo: "PROMEDIO_MINIMO", operador: "MAYOR_O_IGUAL", valor: "" },
    ]);
  }

  function actualizarCriterio(indice: number, cambio: Partial<CriterioElegibilidadDto>) {
    setCriterios((prev) => prev.map((item, idx) => (idx === indice ? { ...item, ...cambio } : item)));
  }

  function quitarCriterio(indice: number) {
    setCriterios((prev) => prev.filter((_, idx) => idx !== indice));
  }

  function agregarDocumento() {
    setDocumentos((prev) => [...prev, { nombre: "", obligatorio: true }]);
  }

  function actualizarDocumento(indice: number, cambio: Partial<DocumentoRequeridoDto>) {
    setDocumentos((prev) => prev.map((item, idx) => (idx === indice ? { ...item, ...cambio } : item)));
  }

  function quitarDocumento(indice: number) {
    setDocumentos((prev) => prev.filter((_, idx) => idx !== indice));
  }

  async function manejarEnvio(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError(null);

    const errorValidacion = validarFormularioCiclo({
      programaId,
      codigoPeriodo,
      fechaApertura,
      fechaCierre,
      cupoNuevos,
      criterios,
      documentos,
      esEdicion,
    });
    if (errorValidacion) {
      setError(errorValidacion);
      return;
    }

    const criteriosLimpios = criterios.map((c) => ({
      tipo: c.tipo,
      operador: c.operador,
      valor: c.valor?.trim() ?? "",
    }));
    const documentosLimpios = documentos.map((d) => ({
      nombre: d.nombre?.trim() ?? "",
      obligatorio: d.obligatorio,
    }));

    setGuardando(true);
    try {
      const resultado = esEdicion && cicloInicial
        ? await actualizarCicloBff(cicloInicial.id, {
            fechaApertura,
            fechaCierre,
            cupoNuevos: Number(cupoNuevos),
            criterios: criteriosLimpios,
            documentos: documentosLimpios,
          })
        : await crearCicloBff({
            programaId,
            codigoPeriodo,
            fechaApertura,
            fechaCierre,
            cupoNuevos: Number(cupoNuevos),
            criterios: criteriosLimpios,
            documentos: documentosLimpios,
          });
      onGuardado(resultado);
    } catch (err) {
      setError(err instanceof ErrorApiAscenso ? err.message : "No se pudo guardar el ciclo.");
    } finally {
      setGuardando(false);
    }
  }

  const opcionesPrograma: OpcionSelect[] = programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }));
  const opcionesPeriodo: OpcionSelect[] = periodos.map((codigo) => ({ valor: codigo, etiqueta: codigo }));

  return (
    <PanelLateral
      abierto={abierto}
      onCerrar={onCerrar}
      bloquearCierre={guardando}
      antetitulo="RF-02 · Ciclo de postulación"
      titulo={esEdicion ? "Editar ciclo en borrador" : "Nuevo ciclo de postulación"}
      descripcion="El día de cierre incluye postulaciones hasta las 23:59 UTC-4. El ciclo permanece oculto hasta publicarse."
    >
      <form id="formulario-ciclo-s3" onSubmit={manejarEnvio} className="flex flex-col gap-6" noValidate>
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}

        {!esEdicion ? (
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <CampoSelect
              etiqueta="Programa"
              placeholder="Selecciona un programa"
              opciones={opcionesPrograma}
              value={programaId}
              onChange={(e) => setProgramaId(e.target.value)}
              disabled={guardando}
            />
            {opcionesPeriodo.length > 0 ? (
              <CampoSelect
                etiqueta="Periodo académico"
                placeholder="Selecciona un periodo"
                opciones={opcionesPeriodo}
                value={codigoPeriodo}
                onChange={(e) => setCodigoPeriodo(e.target.value)}
                disabled={guardando}
              />
            ) : (
              <Campo
                etiqueta="Periodo académico"
                placeholder="Ej. 2026-2"
                value={codigoPeriodo}
                onChange={(e) => setCodigoPeriodo(e.target.value)}
                disabled={guardando}
              />
            )}
          </div>
        ) : null}

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <CampoFecha
            etiqueta="Fecha de apertura (UTC-4)"
            value={fechaApertura}
            onChange={(e) => setFechaApertura(e.target.value)}
            disabled={guardando}
          />
          <CampoFecha
            etiqueta="Fecha de cierre (hasta 23:59 UTC-4)"
            value={fechaCierre}
            onChange={(e) => setFechaCierre(e.target.value)}
            disabled={guardando}
          />
        </div>

        <Campo
          etiqueta="Cupo de becarios nuevos"
          type="number"
          min={1}
          step={1}
          value={cupoNuevos}
          onChange={(e) => setCupoNuevos(e.target.value)}
          ayuda="Independiente del cupo total del programa (R10)."
          disabled={guardando}
        />

        <div className="flex flex-col gap-3 border-t border-[var(--color-border-default)] pt-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 className="font-display text-h3 font-semibold text-[var(--color-text-primary)]">
              Criterios adicionales (opcional)
            </h3>
            <Boton
              variante="terciario"
              onClick={agregarCriterio}
              disabled={guardando}
              icono={<Plus className="size-4" aria-hidden="true" />}
            >
              Agregar criterio
            </Boton>
          </div>
          {criterios.length === 0 ? (
            <p className="text-pequeno text-[var(--color-text-muted)]">
              Sin criterios adicionales configurados.
            </p>
          ) : (
            <div className="flex flex-col gap-4">
              {criterios.map((criterio, idx) => (
                <div
                  key={`criterio-${idx}`}
                  className="flex flex-col gap-3 rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-4"
                >
                  <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                    <CampoSelect
                      etiqueta="Tipo"
                      opciones={OPCIONES_TIPO_CRITERIO}
                      value={criterio.tipo}
                      onChange={(e) =>
                        actualizarCriterio(idx, { tipo: e.target.value as TipoCriterioElegibilidad })
                      }
                      disabled={guardando}
                    />
                    <CampoSelect
                      etiqueta="Operador"
                      opciones={OPCIONES_OPERADOR}
                      value={criterio.operador}
                      onChange={(e) =>
                        actualizarCriterio(idx, { operador: e.target.value as OperadorCriterio })
                      }
                      disabled={guardando}
                    />
                  </div>
                  <div className="flex flex-col gap-3 sm:flex-row sm:items-end">
                    <Campo
                      etiqueta="Valor"
                      placeholder="Ej. 16 o Ingeniería"
                      value={criterio.valor ?? ""}
                      onChange={(e) => actualizarCriterio(idx, { valor: e.target.value })}
                      disabled={guardando}
                    />
                    <Boton
                      variante="terciario"
                      onClick={() => quitarCriterio(idx)}
                      disabled={guardando}
                      aria-label={`Quitar criterio ${idx + 1}`}
                      icono={<Trash2 className="size-4" aria-hidden="true" />}
                    >
                      Quitar
                    </Boton>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>

        <div className="flex flex-col gap-3 border-t border-[var(--color-border-default)] pt-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 className="font-display text-h3 font-semibold text-[var(--color-text-primary)]">
              Documentos requeridos
            </h3>
            <Boton
              variante="terciario"
              onClick={agregarDocumento}
              disabled={guardando}
              icono={<Plus className="size-4" aria-hidden="true" />}
            >
              Agregar documento
            </Boton>
          </div>
          {documentos.length === 0 ? (
            <p className="text-pequeno text-[var(--color-text-muted)]">
              Sin documentos configurados todavía.
            </p>
          ) : (
            <div className="flex flex-col gap-4">
              {documentos.map((doc, idx) => (
                <div
                  key={`doc-${idx}`}
                  className="flex flex-col gap-3 rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-4"
                >
                  <Campo
                    etiqueta="Nombre del documento"
                    placeholder="Ej. Constancia de ingresos"
                    value={doc.nombre ?? ""}
                    onChange={(e) => actualizarDocumento(idx, { nombre: e.target.value })}
                    disabled={guardando}
                  />
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <label className="inline-flex cursor-pointer items-center gap-2 text-cuerpo text-[var(--color-text-primary)]">
                      <input
                        type="checkbox"
                        checked={doc.obligatorio}
                        onChange={(e) => actualizarDocumento(idx, { obligatorio: e.target.checked })}
                        disabled={guardando}
                        className="size-4 accent-[var(--color-bg-brand)]"
                      />
                      <span>Obligatorio para completar la postulación</span>
                    </label>
                    <Boton
                      variante="terciario"
                      onClick={() => quitarDocumento(idx)}
                      disabled={guardando}
                      aria-label={`Quitar documento ${idx + 1}`}
                      icono={<Trash2 className="size-4" aria-hidden="true" />}
                    >
                      Quitar
                    </Boton>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>

        <div className="flex flex-wrap justify-end gap-3 border-t border-[var(--color-border-default)] pt-4">
          <Boton variante="secundario" onClick={onCerrar} disabled={guardando}>
            Cancelar
          </Boton>
          <Boton type="submit" variante="primario" cargando={guardando}>
            {esEdicion ? "Guardar cambios" : "Crear ciclo"}
          </Boton>
        </div>
      </form>
    </PanelLateral>
  );
}
