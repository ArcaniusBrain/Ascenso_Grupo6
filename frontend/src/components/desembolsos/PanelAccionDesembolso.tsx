"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { ConfirmacionConCodigo } from "@/components/ui/ConfirmacionConCodigo";
import { FilaDato } from "@/components/ui/SeccionPanel";
import { Modal } from "@/components/ui/Modal";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import { hoyNegocio } from "@/lib/desembolsos/bandeja";
import { textoDestinatario, type DesembolsoVista } from "@/lib/desembolsos/estados";
import {
  crearCuerpoConfirmacion,
  crearCuerpoMarca,
  crearCuerpoRegistro,
  crearCuerpoResolucion,
  formularioPagoInicial,
  formularioResolucionInicial,
  nuevoOperationId,
  resumenConfirmacion,
  validarResolucion,
  type FormularioPago,
  type FormularioResolucion,
} from "@/lib/desembolsos/pagos";
import { formatearFechaCorta, formatearFechaHora, formatearMoneda } from "@/lib/formato";
import type {
  DesembolsoResueltoRespuesta,
  IncidenciaRegistradaRespuesta,
  PagoConfirmadoRespuesta,
  PagoPendienteBandejaDto,
  PagoRegistradoRespuesta,
  TipoIncidencia,
} from "@/lib/contratos/s4-desembolsos";

export type AccionPanel = "registrar" | "confirmar" | "resolver" | "marcar";

/**
 * Flujos de Finanzas sobre un desembolso (HU-20.1, HU-20.2; D3 y D4), iguales en la bandeja y en la beca. Los que
 * llevan formulario usan el `PanelLateral` de la base (Figma 10, decisión del 20-dic-2026) y marcan el paso del código
 * con «Paso 2 de 2 · Código»; la marca de incidencia es una confirmación corta y sigue en `Modal`:
 * - registrar → el mismo panel pasa a «Confirmar desembolso» con código (`CONFIRMAR_PAGO`);
 * - confirmar un pago ya registrado;
 * - resolver una incidencia: formulario y luego código (`RESOLVER_PAGO`), un solo `POST`;
 * - marcar como fallido o devuelto, con aviso de que es irreversible.
 * El `operationId` es uno por apertura (D3, paso 4). Al terminar, `onTerminado` recarga la vista.
 */
export function PanelAccionDesembolso({
  accion,
  desembolso,
  onCerrar,
  onTerminado,
}: {
  accion: AccionPanel | null;
  desembolso: DesembolsoVista | null;
  onCerrar: () => void;
  onTerminado: () => void;
}) {
  if (!accion || !desembolso) {
    return null;
  }
  // La clave reinicia el estado (y el operationId) en cada apertura.
  const clave = `${accion}-${desembolso.id}`;
  switch (accion) {
    case "registrar":
      return <FlujoRegistrar key={clave} desembolso={desembolso} onCerrar={onCerrar} onTerminado={onTerminado} />;
    case "confirmar":
      return desembolso.pagoPendiente ? (
        <FlujoConfirmar key={clave} desembolso={desembolso} pago={desembolso.pagoPendiente} onCerrar={onCerrar} onTerminado={onTerminado} />
      ) : null;
    case "resolver":
      return <FlujoResolver key={clave} desembolso={desembolso} onCerrar={onCerrar} onTerminado={onTerminado} />;
    case "marcar":
      return <ModalMarcarIncidencia key={clave} desembolso={desembolso} onCerrar={onCerrar} onTerminado={onTerminado} />;
  }
}

interface PropsFlujo {
  desembolso: DesembolsoVista;
  onCerrar: () => void;
  onTerminado: () => void;
}

/** Rótulos del panel cuando hay un formulario antes del código (Figma 10 y 20). */
const PASO_FORMULARIO = "Paso 1 de 2 · Datos";
const PASO_CODIGO = "Paso 2 de 2 · Código";

function FlujoConfirmar({
  desembolso,
  pago,
  paso,
  onCerrar,
  onTerminado,
}: PropsFlujo & { pago: PagoPendienteBandejaDto; paso?: string }) {
  const [operationId] = useState(nuevoOperationId);
  return (
    <ConfirmacionConCodigo
      abierto
      titulo="Confirmar desembolso"
      paso={paso}
      resumen={resumenConfirmacion(desembolso, pago)}
      operacion="CONFIRMAR_PAGO"
      recursoId={desembolso.id}
      etiquetaConfirmar="Confirmar desembolso"
      onConfirmar={async (challengeId, codigo) => {
        await llamarApiBff<PagoConfirmadoRespuesta>(`/api/v1/becas/${encodeURIComponent(desembolso.becaId)}/pagos`, {
          method: "POST",
          body: crearCuerpoConfirmacion(desembolso.id, pago.pagoId, operationId, challengeId, codigo),
        });
      }}
      onCerrar={() => {
        onCerrar();
        // Tras confirmar, cancelar con el pago ya registrado o un «ya fue confirmado», la vista se recarga.
        onTerminado();
      }}
    />
  );
}

function CamposPago<T extends FormularioPago>({
  form,
  errores,
  onCambio,
  deshabilitado,
}: {
  form: T;
  errores: Partial<Record<string, string>>;
  onCambio: (f: T) => void;
  deshabilitado: boolean;
}) {
  return (
    <>
      <CampoFecha
        etiqueta="Fecha del pago"
        value={form.fecha}
        error={errores.fecha}
        disabled={deshabilitado}
        onChange={(e) => onCambio({ ...form, fecha: e.target.value })}
      />
      <Campo
        etiqueta="Monto"
        inputMode="decimal"
        value={form.monto}
        error={errores.monto}
        disabled={deshabilitado}
        onChange={(e) => onCambio({ ...form, monto: e.target.value })}
      />
      <Campo
        etiqueta="Método"
        placeholder="Por ejemplo, transferencia bancaria"
        value={form.metodo}
        error={errores.metodo}
        disabled={deshabilitado}
        onChange={(e) => onCambio({ ...form, metodo: e.target.value })}
      />
    </>
  );
}

function FlujoRegistrar({ desembolso, onCerrar, onTerminado }: PropsFlujo) {
  const [operationId] = useState(nuevoOperationId);
  const [form, setForm] = useState<FormularioPago>(() => formularioPagoInicial(desembolso));
  const [errores, setErrores] = useState<Partial<Record<string, string>>>({});
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [registrado, setRegistrado] = useState<PagoRegistradoRespuesta | null>(null);

  if (registrado) {
    // Paso 2 (D3): el mismo panel pasa a la confirmación con código.
    return (
      <FlujoConfirmar
        desembolso={desembolso}
        pago={{ pagoId: registrado.pagoId, fecha: registrado.fecha, monto: registrado.monto, moneda: registrado.moneda, metodo: form.metodo.trim() }}
        paso={PASO_CODIGO}
        onCerrar={onCerrar}
        onTerminado={onTerminado}
      />
    );
  }

  async function guardar() {
    const r = crearCuerpoRegistro(form, desembolso, operationId);
    if (!r.ok) {
      setErrores(r.errores);
      return;
    }
    setErrores({});
    setError(null);
    setEnviando(true);
    try {
      const resp = await llamarApiBff<PagoRegistradoRespuesta>(
        `/api/v1/becas/${encodeURIComponent(desembolso.becaId)}/desembolsos/${encodeURIComponent(desembolso.id)}/pagos`,
        { method: "POST", body: r.cuerpo }
      );
      setRegistrado(resp);
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <PanelLateral
      abierto
      titulo="Registrar pago"
      antetitulo={PASO_FORMULARIO}
      onCerrar={onCerrar}
      bloquearCierre={enviando}
      pie={
        <>
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="secundario" anchoCompleto onClick={onCerrar} disabled={enviando}>
              Cancelar
            </Boton>
            <Boton anchoCompleto cargando={enviando} onClick={guardar}>
              Registrar y confirmar
            </Boton>
          </div>
          <p className="text-pequeno text-[var(--color-text-muted)]">
            El pago queda registrado y pendiente hasta que lo confirmes con el código que te enviaremos.
          </p>
        </>
      }
    >
      <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
        <FilaDato etiqueta="Becario" valor={desembolso.becarioNombre} />
        <FilaDato etiqueta="Fecha prevista" valor={formatearFechaCorta(desembolso.fechaPrevista)} />
        <FilaDato etiqueta="Monto programado" valor={formatearMoneda(desembolso.monto, desembolso.moneda)} />
        <FilaDato etiqueta="Destinatario" valor={textoDestinatario(desembolso)} />
      </div>
      <div className="flex flex-col gap-4">
        <CamposPago form={form} errores={errores} onCambio={setForm} deshabilitado={enviando} />
      </div>
      {error ? <Aviso tono="peligro">{error}</Aviso> : null}
    </PanelLateral>
  );
}

function FlujoResolver({ desembolso, onCerrar, onTerminado }: PropsFlujo) {
  const [operationId] = useState(nuevoOperationId);
  const [form, setForm] = useState<FormularioResolucion>(() => formularioResolucionInicial(desembolso, hoyNegocio(new Date())));
  const [errores, setErrores] = useState<Partial<Record<string, string>>>({});
  const [pidiendoCodigo, setPidiendoCodigo] = useState(false);

  if (pidiendoCodigo) {
    return (
      <ConfirmacionConCodigo
        abierto
        titulo="Confirmar resolución"
        paso={PASO_CODIGO}
        resumen={[
          ...resumenConfirmacion(desembolso, {
            fecha: form.fecha,
            monto: Number(form.monto.replace(",", ".")),
            moneda: desembolso.moneda,
            metodo: form.metodo.trim(),
          }),
          { etiqueta: "Resolución", valor: form.descripcion.trim() },
        ]}
        operacion="RESOLVER_PAGO"
        recursoId={desembolso.id}
        etiquetaConfirmar="Confirmar resolución"
        onConfirmar={async (challengeId, codigo) => {
          await llamarApiBff<DesembolsoResueltoRespuesta>(`/api/v1/desembolsos/${encodeURIComponent(desembolso.id)}/resolver`, {
            method: "POST",
            body: crearCuerpoResolucion(form, desembolso, operationId, challengeId, codigo),
          });
        }}
        onCerrar={() => {
          onCerrar();
          onTerminado();
        }}
      />
    );
  }

  function continuar() {
    const e = validarResolucion(form);
    if (e) {
      setErrores(e);
      return;
    }
    setErrores({});
    setPidiendoCodigo(true);
  }

  return (
    <PanelLateral
      abierto
      titulo="Resolver desembolso"
      antetitulo={PASO_FORMULARIO}
      onCerrar={onCerrar}
      pie={
        <div className="flex flex-col-reverse gap-3 sm:flex-row">
          <Boton variante="secundario" anchoCompleto onClick={onCerrar}>
            Cancelar
          </Boton>
          <Boton anchoCompleto onClick={continuar}>
            Continuar
          </Boton>
        </div>
      }
    >
      <div className="border-t-2 border-[var(--color-border-strong)] pt-2">
        <FilaDato etiqueta="Becario" valor={desembolso.becarioNombre} />
        <FilaDato etiqueta="Fecha prevista" valor={formatearFechaCorta(desembolso.fechaPrevista)} />
        <FilaDato etiqueta="Destinatario" valor={textoDestinatario(desembolso)} />
      </div>
      <div className="flex flex-col gap-4">
        <CampoArea
          etiqueta="¿Cómo se resolvió?"
          value={form.descripcion}
          error={errores.descripcion}
          onChange={(e) => setForm({ ...form, descripcion: e.target.value })}
        />
        <CamposPago form={form} errores={errores} onCambio={setForm} deshabilitado={false} />
      </div>
    </PanelLateral>
  );
}

function ModalMarcarIncidencia({ desembolso, onCerrar, onTerminado }: PropsFlujo) {
  const [operationId] = useState(nuevoOperationId);
  const [tipo, setTipo] = useState<TipoIncidencia | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [marca, setMarca] = useState<IncidenciaRegistradaRespuesta | null>(null);

  async function guardar() {
    const r = crearCuerpoMarca(tipo, operationId);
    if (!r.ok) {
      setError(r.error);
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      setMarca(
        await llamarApiBff<IncidenciaRegistradaRespuesta>(`/api/v1/desembolsos/${encodeURIComponent(desembolso.id)}/marcar-incidencia`, {
          method: "POST",
          body: r.cuerpo,
        })
      );
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setEnviando(false);
    }
  }

  function cerrar() {
    onCerrar();
    if (marca) {
      onTerminado();
    }
  }

  return (
    <Modal
      abierto
      onCerrar={enviando ? () => undefined : cerrar}
      titulo="Marcar como fallido o devuelto"
      descripcion={`${desembolso.becarioNombre}, ${formatearMoneda(desembolso.monto, desembolso.moneda)} del ${formatearFechaCorta(desembolso.fechaPrevista)}.`}
    >
      <div className="flex flex-col gap-5">
        {marca ? (
          <Aviso tono="exito">
            Marca registrada{marca.autorNombre ? ` por ${marca.autorNombre}` : ""}
            {marca.fechaIncidenciaUtc ? ` el ${formatearFechaHora(marca.fechaIncidenciaUtc)}` : ""}.
          </Aviso>
        ) : (
          <>
            <Aviso tono="alerta">La marca no se puede deshacer. El desembolso quedará como no pagado hasta que se resuelva.</Aviso>
            <fieldset className="flex flex-col gap-3">
              <legend className="pb-2 text-etiqueta font-medium text-[var(--color-text-secondary)]">¿Qué pasó con el pago?</legend>
              {(["Fallido", "Devuelto"] as const).map((t) => (
                <label
                  key={t}
                  className={`flex cursor-pointer items-center gap-2 rounded-[var(--radius-md)] border px-4 py-3 text-cuerpo ${
                    tipo === t ? "border-2 border-[var(--color-border-brand)]" : "border-[var(--color-border-strong)]"
                  }`}
                >
                  <input type="radio" name={`tipo-${desembolso.id}`} checked={tipo === t} onChange={() => setTipo(t)} disabled={enviando} />
                  {t === "Fallido" ? "Fallido: el pago no llegó" : "Devuelto: el pago llegó y fue devuelto"}
                </label>
              ))}
            </fieldset>
          </>
        )}
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}
        <div className="flex flex-col-reverse gap-3 sm:flex-row sm:justify-end">
          <Boton variante="secundario" onClick={cerrar} disabled={enviando}>
            {marca ? "Cerrar" : "Cancelar"}
          </Boton>
          {marca ? null : (
            <Boton variante="peligro" cargando={enviando} onClick={guardar}>
              Guardar marca
            </Boton>
          )}
        </div>
      </div>
    </Modal>
  );
}
