"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { ErrorApiAscenso } from "@/lib/bff/client";
import { registrarConsulta } from "@/lib/comunicaciones/cliente";
import {
  MENSAJE_SIN_POSTULACION_NI_BECA,
  validarNuevaConsulta,
  type ModoSujetoConsulta,
} from "@/lib/comunicaciones/consultas";
import type {
  DetalleConsultaDto,
  ReferenciaConsultaPropia,
} from "@/lib/contratos/s6-comunicaciones";

export interface FormularioNuevaConsultaProps {
  abierto: boolean;
  onCerrar: () => void;
  referenciasPropias: readonly ReferenciaConsultaPropia[];
  programas: Array<{ id: string; nombre: string }>;
  onCreada: (consulta: DetalleConsultaDto) => void;
}

export function FormularioNuevaConsulta({
  abierto,
  onCerrar,
  referenciasPropias,
  programas,
  onCreada,
}: FormularioNuevaConsultaProps) {
  const [modoSujeto, setModoSujeto] = useState<ModoSujetoConsulta>(() =>
    referenciasPropias.length > 0 ? "VINCULADA" : "VINCULADA"
  );
  const [referenciaSeleccionadaId, setReferenciaSeleccionadaId] = useState<string>("");
  const [programaGeneralId, setProgramaGeneralId] = useState<string>("");
  const [asunto, setAsunto] = useState<string>("");
  const [mensaje, setMensaje] = useState<string>("");
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState<boolean>(false);

  const sinReferencias = referenciasPropias.length === 0;

  async function manejarEnvio(e: React.FormEvent) {
    e.preventDefault();
    setError(null);

    const validacion = validarNuevaConsulta({
      asunto,
      mensaje,
      modoSujeto,
      referenciaSeleccionadaId,
      referenciasDisponibles: referenciasPropias,
      programaGeneralId,
    });

    if (!validacion.valido || !validacion.payload) {
      setError(validacion.error);
      return;
    }

    setEnviando(true);
    try {
      const creada = await registrarConsulta(validacion.payload);
      setAsunto("");
      setMensaje("");
      setReferenciaSeleccionadaId("");
      setProgramaGeneralId("");
      onCreada(creada);
      onCerrar();
    } catch (err) {
      setError(
        err instanceof ErrorApiAscenso
          ? err.message
          : "No se pudo enviar tu consulta. Intenta nuevamente."
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <PanelLateral
      abierto={abierto}
      onCerrar={onCerrar}
      bloquearCierre={enviando}
      titulo="Nueva consulta"
      descripcion="Envía tu mensaje en texto plano al equipo de coordinación."
      pie={
        <div className="flex flex-wrap justify-end gap-3 pt-2">
          <Boton variante="secundario" disabled={enviando} onClick={onCerrar}>
            Cancelar
          </Boton>
          <Boton variante="primario" type="submit" form="form-nueva-consulta" cargando={enviando}>
            Enviar consulta
          </Boton>
        </div>
      }
    >
      <form id="form-nueva-consulta" onSubmit={manejarEnvio} className="flex flex-col gap-5">
        <CampoSelect
          etiqueta="Tipo de consulta"
          value={modoSujeto}
          onChange={(e) => {
            setModoSujeto(e.target.value as ModoSujetoConsulta);
            setError(null);
          }}
          opciones={[
            { valor: "VINCULADA", etiqueta: "Asociada a mi postulación o beca" },
            { valor: "SIN_SUJETO", etiqueta: "Consulta general (sin postulación ni beca)" },
          ]}
        />

        {modoSujeto === "VINCULADA" ? (
          sinReferencias ? (
            <Aviso tono="alerta">{MENSAJE_SIN_POSTULACION_NI_BECA}</Aviso>
          ) : (
            <CampoSelect
              etiqueta="Postulación o beca"
              value={referenciaSeleccionadaId}
              onChange={(e) => {
                setReferenciaSeleccionadaId(e.target.value);
                setError(null);
              }}
              placeholder="Selecciona una postulación o beca"
              opciones={referenciasPropias.map((ref) => ({
                valor: `${ref.tipo}:${ref.referenciaId}`,
                etiqueta: ref.etiqueta,
              }))}
            />
          )
        ) : (
          <CampoSelect
            etiqueta="Programa (opcional)"
            value={programaGeneralId}
            onChange={(e) => setProgramaGeneralId(e.target.value)}
            placeholder="Sin programa específico"
            opciones={programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }))}
          />
        )}

        <Campo
          etiqueta="Asunto"
          value={asunto}
          onChange={(e) => {
            setAsunto(e.target.value);
            setError(null);
          }}
          placeholder="Ej. Consulta sobre fecha de resultado"
        />

        <CampoArea
          etiqueta="Mensaje"
          rows={5}
          value={mensaje}
          onChange={(e) => {
            setMensaje(e.target.value);
            setError(null);
          }}
          placeholder="Escribe tu consulta en texto plano..."
          ayuda="El mensaje se guarda y se muestra literalmente como texto plano."
        />

        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
      </form>
    </PanelLateral>
  );
}
