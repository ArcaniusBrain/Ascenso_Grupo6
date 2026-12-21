"use client";

import { useState } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { ConfirmacionConCodigo } from "@/components/ui/ConfirmacionConCodigo";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { ErrorApiAscenso, llamarApiBff } from "@/lib/bff/client";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import { nuevoOperationId } from "@/lib/desembolsos/pagos";
import {
  MENSAJE_SIN_DATOS_TITULAR,
  MOTIVO_CONSULTA_FINANZAS,
  accionTitular,
  crearCuerpoDatosPago,
  formularioDatosPagoInicial,
  sinNumeroDeCuenta,
  validarDatosPago,
  type ConsultaDatosPago,
  type FormularioDatosPago,
} from "@/lib/desembolsos/datosPago";
import { formatearFechaHora } from "@/lib/formato";
import type { ConsultaDatosPagoDto, DatosPagoDto } from "@/lib/contratos/s4-desembolsos";

function DatosVigentes({ datos, tituloHistorial }: { datos: DatosPagoDto; tituloHistorial: string }) {
  return (
    <div className="flex flex-col gap-6">
      <div>
        <FilaDato conBorde etiqueta="Titular" valor={datos.titular} />
        <FilaDato conBorde etiqueta="Cédula del titular" valor={datos.cedulaTitular} />
        <FilaDato conBorde etiqueta="Banco" valor={datos.banco} />
        <FilaDato conBorde etiqueta="Tipo de cuenta" valor={datos.tipoCuenta} />
        <FilaDato conBorde etiqueta="Cuenta" valor={datos.numeroCuentaEnmascarado} />
        {datos.telefonoPagoMovil ? (
          <FilaDato conBorde etiqueta="Pago móvil" valor={`${datos.telefonoPagoMovil}${datos.bancoPagoMovil ? `, ${datos.bancoPagoMovil}` : ""}`} />
        ) : null}
        <FilaDato
          etiqueta="Última actualización"
          valor={`${datos.ultimaActualizacionPorNombre}, ${formatearFechaHora(datos.ultimaActualizacionEnUtc)}`}
        />
      </div>
      {tituloHistorial ? (
        <div className="flex flex-col gap-2">
          <h3 className="font-display text-h3 font-semibold text-[var(--color-text-primary)]">{tituloHistorial}</h3>
          <TablaResponsive<ConsultaDatosPagoDto>
            titulo="Consultas de los datos de pago"
            filas={[...datos.consultas].reverse()}
            claveFila={(c) => c.id}
            vacio="Nadie del personal ha consultado estos datos."
            columnas={[
              { id: "quien", encabezado: "Quién", principal: true, celda: (c) => c.usuarioNombre },
              { id: "cuando", encabezado: "Fecha", anchoRem: 10, celda: (c) => formatearFechaHora(c.consultadoEnUtc) },
              { id: "motivo", encabezado: "Motivo", anchoRem: 16, celda: (c) => c.motivo },
            ]}
          />
        </div>
      ) : null}
    </div>
  );
}

/**
 * Pestaña «Datos de pago» de la beca (HU-20.3; D6).
 * - El titular ve su cuenta enmascarada y la registra o modifica con código (`MODIFICAR_DATOS_PAGO`); cancelar no
 *   envía nada y el número de cuenta no se conserva en el estado.
 * - Finanzas la consulta solo cuando lo pide, porque cada consulta queda registrada, y no puede modificarla.
 */
export function DatosPagoBeca({
  becaId,
  estadoBeca,
  nombreTitular,
  esTitular,
  consultaInicial,
}: {
  becaId: string;
  estadoBeca: string;
  nombreTitular: string | null;
  esTitular: boolean;
  consultaInicial: ConsultaDatosPago | null;
}) {
  const [consulta, setConsulta] = useState<ConsultaDatosPago | null>(consultaInicial);
  const [consultando, setConsultando] = useState(false);
  const [form, setForm] = useState<FormularioDatosPago | null>(null);
  const [errores, setErrores] = useState<Partial<Record<keyof FormularioDatosPago, string>>>({});
  const [pidiendoCodigo, setPidiendoCodigo] = useState(false);
  const [operationId, setOperationId] = useState<string>("");
  const ruta = `/api/v1/becas/${encodeURIComponent(becaId)}/datos-pago`;

  async function consultarComoFinanzas() {
    setConsultando(true);
    try {
      const datos = await llamarApiBff<DatosPagoDto>(`${ruta}?motivo=${encodeURIComponent(MOTIVO_CONSULTA_FINANZAS)}`);
      setConsulta({ tipo: "datos", datos });
    } catch (e) {
      setConsulta(
        e instanceof ErrorApiAscenso && e.status === 404
          ? { tipo: "sinDatos", mensaje: e.message }
          : { tipo: "error", mensaje: mensajeDeError(e) }
      );
    } finally {
      setConsultando(false);
    }
  }

  function abrirFormulario() {
    setForm(formularioDatosPagoInicial(consulta?.tipo === "datos" ? consulta.datos : null, nombreTitular));
    setErrores({});
    setOperationId(nuevoOperationId());
  }

  function cancelar() {
    // HU-20.3 Escenario 7: no se envía nada y el número de cuenta no queda en memoria.
    setForm(null);
    setPidiendoCodigo(false);
  }

  function continuar() {
    if (!form) {
      return;
    }
    const e = validarDatosPago(form);
    setErrores(e);
    if (Object.keys(e).length === 0) {
      setPidiendoCodigo(true);
    }
  }

  if (!esTitular) {
    return (
      <SeccionPanel titulo="Datos de pago del becario">
        <div className="flex flex-col gap-6 pt-4">
          {consulta === null ? (
            <>
              <Aviso tono="info">Cada consulta queda registrada con tu nombre, la fecha y el motivo, y el becario la puede ver.</Aviso>
              <div>
                <Boton cargando={consultando} onClick={consultarComoFinanzas}>
                  Consultar datos de pago
                </Boton>
              </div>
            </>
          ) : consulta.tipo === "datos" ? (
            <DatosVigentes datos={consulta.datos} tituloHistorial="Historial de consultas" />
          ) : (
            <Aviso tono={consulta.tipo === "sinDatos" ? "info" : "peligro"}>{consulta.mensaje}</Aviso>
          )}
        </div>
      </SeccionPanel>
    );
  }

  const accion = consulta ? accionTitular(consulta, estadoBeca) : { tipo: "ninguna" as const, motivo: null };
  const modificar = accion.tipo === "modificar";

  return (
    <SeccionPanel titulo="Tus datos de pago">
      <div className="flex flex-col gap-6 pt-4">
        {consulta?.tipo === "datos" ? <DatosVigentes datos={consulta.datos} tituloHistorial="Quién consultó tus datos" /> : null}
        {consulta?.tipo === "sinDatos" ? <p className="text-cuerpo text-[var(--color-text-secondary)]">{MENSAJE_SIN_DATOS_TITULAR}</p> : null}
        {consulta?.tipo === "error" ? <Aviso tono="peligro">{consulta.mensaje}</Aviso> : null}
        {accion.tipo === "ninguna" && accion.motivo ? <Aviso tono="info">{accion.motivo}</Aviso> : null}
        {accion.tipo === "registrar" || accion.tipo === "modificar" ? (
          <div>
            <Boton onClick={abrirFormulario}>{modificar ? "Modificar datos de pago" : "Registrar datos de pago"}</Boton>
          </div>
        ) : null}
      </div>

      <PanelLateral
        abierto={form !== null && !pidiendoCodigo}
        titulo={modificar ? "Modificar datos de pago" : "Registrar datos de pago"}
        antetitulo="Paso 1 de 2 · Datos"
        onCerrar={cancelar}
        pie={
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="secundario" anchoCompleto onClick={cancelar}>
              Cancelar
            </Boton>
            <Boton anchoCompleto onClick={continuar}>
              Continuar
            </Boton>
          </div>
        }
      >
        {form ? (
          <div className="flex flex-col gap-4">
            <Campo etiqueta="Titular de la cuenta" value={form.titular} error={errores.titular} onChange={(e) => setForm({ ...form, titular: e.target.value })} />
            <Campo
              etiqueta="Cédula del titular"
              ayuda="Si la dejas vacía, se usa tu cédula."
              value={form.cedulaTitular}
              onChange={(e) => setForm({ ...form, cedulaTitular: e.target.value })}
            />
            <Campo etiqueta="Banco" value={form.banco} error={errores.banco} onChange={(e) => setForm({ ...form, banco: e.target.value })} />
            <Campo
              etiqueta="Tipo de cuenta"
              placeholder="Por ejemplo, ahorro o corriente"
              value={form.tipoCuenta}
              error={errores.tipoCuenta}
              onChange={(e) => setForm({ ...form, tipoCuenta: e.target.value })}
            />
            <Campo
              etiqueta="Número de cuenta"
              inputMode="numeric"
              autoComplete="off"
              ayuda={consulta?.tipo === "datos" ? `La cuenta vigente es ${consulta.datos.numeroCuentaEnmascarado}. Escribe la nueva completa.` : undefined}
              value={form.numeroCuenta}
              error={errores.numeroCuenta}
              onChange={(e) => setForm({ ...form, numeroCuenta: e.target.value })}
            />
            <Campo
              etiqueta="Teléfono de pago móvil (opcional)"
              inputMode="tel"
              value={form.telefonoPagoMovil}
              onChange={(e) => setForm({ ...form, telefonoPagoMovil: e.target.value })}
            />
            <Campo
              etiqueta="Banco de pago móvil (opcional)"
              value={form.bancoPagoMovil}
              onChange={(e) => setForm({ ...form, bancoPagoMovil: e.target.value })}
            />
          </div>
        ) : null}
      </PanelLateral>

      {form ? (
        <ConfirmacionConCodigo
          abierto={pidiendoCodigo}
          titulo={modificar ? "Confirmar cambio" : "Confirmar registro"}
          paso="Paso 2 de 2 · Código"
          resumen={[
            { etiqueta: "Titular", valor: form.titular.trim() },
            { etiqueta: "Banco", valor: form.banco.trim() },
            { etiqueta: "Tipo de cuenta", valor: form.tipoCuenta.trim() },
            { etiqueta: "Cuenta", valor: `terminada en ${form.numeroCuenta.replace(/\D/g, "").slice(-4)}` },
          ]}
          operacion="MODIFICAR_DATOS_PAGO"
          recursoId={becaId}
          etiquetaConfirmar={modificar ? "Guardar cambio" : "Guardar datos"}
          onConfirmar={async (challengeId, codigo) => {
            const datos = await llamarApiBff<DatosPagoDto>(ruta, {
              method: "PUT",
              body: crearCuerpoDatosPago(form, operationId, challengeId, codigo),
            });
            setConsulta({ tipo: "datos", datos });
          }}
          onConfirmado={() => setForm((f) => (f ? sinNumeroDeCuenta(f) : f))}
          onCerrar={cancelar}
        />
      ) : null}
    </SeccionPanel>
  );
}
