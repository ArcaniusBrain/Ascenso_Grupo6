"use client";

import { useMemo, useState } from "react";
import { RefreshCw, Send } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import {
  actualizarCanalesNotificacion,
  actualizarRecordatoriosPrograma,
  consultarRegistrosEnvio,
  iniciarEnvioMasivoCiclo,
  obtenerConfiguracionNotificaciones,
  reintentarEnviosFallidosLote,
} from "@/lib/comunicaciones/cliente";
import {
  CANALES_ADICIONALES_DISPONIBLES,
  HITOS_ENVIO_MASIVO,
  MENSAJE_CORREO_MINIMO,
  etiquetaCanal,
  etiquetaCicloNotificacion,
  formatearFechaHoraUtc4,
  normalizarCanalNotificacion,
  parsearYValidarDiasAnticipacion,
  presentacionEstadoEnvio,
  resumirLotesConFallidos,
  validarActualizacionCanales,
} from "@/lib/comunicaciones/notificaciones";
import type {
  CanalNotificacionTipo,
  CicloResumenNotificacionDto,
  ConfiguracionNotificacionProgramaDto,
  EstadoEnvioNotificacion,
  RegistroEnvioDto,
  ResultadoEnvioMasivoDto,
} from "@/lib/contratos/s6-comunicaciones";

export interface PanelNotificacionesProps {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  programas: Array<{ id: string; nombre: string }>;
  ciclos: CicloResumenNotificacionDto[];
  programaInicialId: string;
  configuracionInicial: ConfiguracionNotificacionProgramaDto | null;
  registrosIniciales: RegistroEnvioDto[];
  errorInicial: string | null;
}

export function PanelNotificaciones({
  usuario,
  periodoActual,
  programas,
  ciclos,
  programaInicialId,
  configuracionInicial,
  registrosIniciales,
  errorInicial,
}: PanelNotificacionesProps) {
  const [programaId, setProgramaId] = useState(programaInicialId);
  const [config, setConfig] = useState<ConfiguracionNotificacionProgramaDto | null>(configuracionInicial);
  const [registros, setRegistros] = useState<RegistroEnvioDto[]>(registrosIniciales);
  const [errorGeneral, setErrorGeneral] = useState<string | null>(errorInicial);
  const [avisoExito, setAvisoExito] = useState<string | null>(null);
  const [cargandoPrograma, setCargandoPrograma] = useState(false);

  // Canales (HU-29.1)
  const [canalesAdicionales, setCanalesAdicionales] = useState<CanalNotificacionTipo[]>(() =>
    (configuracionInicial?.canalesAdicionales ?? [])
      .map((c) => normalizarCanalNotificacion(c))
      .filter((c) => c !== "Correo")
  );
  const [errorCanales, setErrorCanales] = useState<string | null>(null);
  const [guardandoCanales, setGuardandoCanales] = useState(false);

  // Recordatorios (HU-30.1)
  const [diasTexto, setDiasTexto] = useState<string>(() =>
    (configuracionInicial?.diasAnticipacionRecordatorio ?? []).join(", ")
  );
  const [errorDias, setErrorDias] = useState<string | null>(null);
  const [guardandoDias, setGuardandoDias] = useState(false);

  // Envío masivo por ciclo (HU-29.2)
  const ciclosDelPrograma = useMemo(
    () => ciclos.filter((c) => c.programaId === programaId),
    [ciclos, programaId]
  );
  const [cicloId, setCicloId] = useState<string>(() => ciclosDelPrograma[0]?.id ?? "");
  const [hitoMasivo, setHitoMasivo] = useState<string>(HITOS_ENVIO_MASIVO[0].valor);
  const [enviandoMasivo, setEnviandoMasivo] = useState(false);
  const [resultadoMasivo, setResultadoMasivo] = useState<ResultadoEnvioMasivoDto | null>(null);
  const [errorMasivo, setErrorMasivo] = useState<string | null>(null);

  // Trazabilidad y reintento selectivo
  const [filtroEstado, setFiltroEstado] = useState<EstadoEnvioNotificacion | "">("");
  const [cargandoRegistros, setCargandoRegistros] = useState(false);
  const [reintentandoLoteId, setReintentandoLoteId] = useState<string | null>(null);

  const lotesConFallidos = useMemo(() => resumirLotesConFallidos(registros), [registros]);

  async function cambiarPrograma(nuevoProgramaId: string) {
    setProgramaId(nuevoProgramaId);
    setErrorGeneral(null);
    setErrorCanales(null);
    setErrorDias(null);
    setErrorMasivo(null);
    setAvisoExito(null);
    setResultadoMasivo(null);

    const ciclosFiltrados = ciclos.filter((c) => c.programaId === nuevoProgramaId);
    setCicloId(ciclosFiltrados[0]?.id ?? "");

    if (!nuevoProgramaId) {
      setConfig(null);
      setRegistros([]);
      return;
    }

    setCargandoPrograma(true);
    try {
      const [nuevaConfig, nuevosRegistros] = await Promise.all([
        obtenerConfiguracionNotificaciones(nuevoProgramaId),
        consultarRegistrosEnvio({ programaId: nuevoProgramaId, estado: filtroEstado }),
      ]);
      setConfig(nuevaConfig);
      setCanalesAdicionales(
        (nuevaConfig.canalesAdicionales ?? [])
          .map((c) => normalizarCanalNotificacion(c))
          .filter((c) => c !== "Correo")
      );
      setDiasTexto((nuevaConfig.diasAnticipacionRecordatorio ?? []).join(", "));
      setRegistros(Array.isArray(nuevosRegistros) ? nuevosRegistros : []);
    } catch (err) {
      setConfig(null);
      setRegistros([]);
      setErrorGeneral(
        err instanceof ErrorApiAscenso ? err.message : "No se pudo cargar la configuración del programa."
      );
    } finally {
      setCargandoPrograma(false);
    }
  }

  function alternarCanalAdicional(canal: CanalNotificacionTipo) {
    setErrorCanales(null);
    setCanalesAdicionales((actuales) =>
      actuales.includes(canal) ? actuales.filter((c) => c !== canal) : [...actuales, canal]
    );
  }

  async function guardarCanales() {
    if (!programaId) {
      return;
    }
    setErrorCanales(null);
    setAvisoExito(null);
    const validacion = validarActualizacionCanales(true, canalesAdicionales);
    if (!validacion.valido) {
      setErrorCanales(validacion.error);
      return;
    }

    setGuardandoCanales(true);
    try {
      const actualizada = await actualizarCanalesNotificacion(programaId, {
        incluirCorreo: true,
        canalesAdicionales: validacion.canalesAdicionales,
      });
      setConfig(actualizada);
      setCanalesAdicionales(
        actualizada.canalesAdicionales
          .map((c) => normalizarCanalNotificacion(c))
          .filter((c) => c !== "Correo")
      );
      setAvisoExito("Canales de notificación actualizados para este programa.");
    } catch (err) {
      setErrorCanales(
        err instanceof ErrorApiAscenso ? err.message : "No se pudieron guardar los canales."
      );
    } finally {
      setGuardandoCanales(false);
    }
  }

  async function guardarRecordatorios() {
    if (!programaId) {
      return;
    }
    setErrorDias(null);
    setAvisoExito(null);
    const validacion = parsearYValidarDiasAnticipacion(diasTexto);
    if (!validacion.valido) {
      setErrorDias(validacion.error);
      return;
    }

    setGuardandoDias(true);
    try {
      const actualizada = await actualizarRecordatoriosPrograma(programaId, {
        diasAnticipacion: validacion.dias,
      });
      setConfig(actualizada);
      setDiasTexto(actualizada.diasAnticipacionRecordatorio.join(", "));
      setAvisoExito("Días de anticipación de recordatorios guardados.");
    } catch (err) {
      setErrorDias(
        err instanceof ErrorApiAscenso ? err.message : "No se pudieron guardar los recordatorios."
      );
    } finally {
      setGuardandoDias(false);
    }
  }

  async function dispararEnvioMasivo() {
    if (!programaId || !cicloId) {
      setErrorMasivo("Selecciona un ciclo del programa para iniciar el envío masivo.");
      return;
    }
    const ciclo = ciclosDelPrograma.find((c) => c.id === cicloId);
    if (!ciclo) {
      setErrorMasivo("El ciclo seleccionado no pertenece a este programa.");
      return;
    }

    setErrorMasivo(null);
    setAvisoExito(null);
    setEnviandoMasivo(true);
    try {
      const resultado = await iniciarEnvioMasivoCiclo({
        programaId,
        cicloId: ciclo.id,
        nombreCiclo: etiquetaCicloNotificacion(ciclo),
        hito: hitoMasivo,
        destinatarios: null,
      });
      setResultadoMasivo(resultado);
      if (resultado.totalDestinatarios === 0) {
        setAvisoExito("El ciclo no tiene destinatarios registrados; no se generaron envíos.");
      } else {
        setAvisoExito(
          `Envío masivo encolado en segundo plano: ${resultado.enviosEncolados} envíos encolados (${resultado.omitidosPorIdempotencia} omitidos por idempotencia).`
        );
      }
      await recargarRegistros(filtroEstado);
    } catch (err) {
      setErrorMasivo(
        err instanceof ErrorApiAscenso ? err.message : "No se pudo encolar el envío masivo."
      );
    } finally {
      setEnviandoMasivo(false);
    }
  }

  async function recargarRegistros(estadoNuevo: EstadoEnvioNotificacion | "") {
    if (!programaId) {
      return;
    }
    setFiltroEstado(estadoNuevo);
    setCargandoRegistros(true);
    try {
      const datos = await consultarRegistrosEnvio({
        programaId,
        estado: estadoNuevo,
      });
      setRegistros(Array.isArray(datos) ? datos : []);
    } catch (err) {
      setErrorGeneral(
        err instanceof ErrorApiAscenso ? err.message : "No se pudieron consultar los registros de envío."
      );
    } finally {
      setCargandoRegistros(false);
    }
  }

  async function reintentarFallidos(loteId: string) {
    if (!programaId) {
      return;
    }
    setReintentandoLoteId(loteId);
    setAvisoExito(null);
    setErrorGeneral(null);
    try {
      const res = await reintentarEnviosFallidosLote(loteId, { programaId });
      setAvisoExito(
        `Reintento selectivo encolado para el lote ${res.loteId.slice(0, 8)}: ${res.enviosReencolados} envíos fallidos reencolados.`
      );
      await recargarRegistros(filtroEstado);
    } catch (err) {
      setErrorGeneral(
        err instanceof ErrorApiAscenso ? err.message : "No se pudo reintentar los envíos fallidos."
      );
    } finally {
      setReintentandoLoteId(null);
    }
  }

  const columnasRegistros: ColumnaTabla<RegistroEnvioDto>[] = [
    {
      id: "destinatario",
      encabezado: "Destinatario",
      principal: true,
      celda: (fila) => (
        <span className="break-all">
          {fila.destinatarioDireccion || fila.destinatarioId.slice(0, 8)}
        </span>
      ),
    },
    {
      id: "hito",
      encabezado: "Hito",
      celda: (fila) => (
        <span className="break-words">
          {fila.hito}
          {fila.anticipacionDias > 0 ? ` (${fila.anticipacionDias}d)` : ""}
        </span>
      ),
    },
    {
      id: "canal",
      encabezado: "Canal",
      anchoRem: 8,
      celda: (fila) => etiquetaCanal(fila.canal),
    },
    {
      id: "estado",
      encabezado: "Estado",
      anchoRem: 8,
      celda: (fila) => {
        const info = presentacionEstadoEnvio(fila.estado);
        return <Estado texto={info.etiqueta} tono={info.tono} />;
      },
    },
    {
      id: "fecha",
      encabezado: "Registro (UTC-4)",
      anchoRem: 11,
      celda: (fila) => formatearFechaHoraUtc4(fila.entregadoEnUtc ?? fila.creadoEnUtc),
    },
    {
      id: "detalle",
      encabezado: "Detalle",
      celda: (fila) => (
        <span className="break-words text-pequeno">
          {fila.detalleError ? fila.detalleError : `${fila.intentos} intento(s)`}
        </span>
      ),
    },
  ];

  const bloqueadoPorPermiso = Boolean(errorGeneral && !config);

  return (
    <FranjaEstado
      tono="proceso"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Notificaciones y recordatorios"
      subtitulo="Configura los canales, días de anticipación (UTC-4 hasta las 23:59), envíos masivos y trazabilidad de tus programas."
    >
      <div className="flex flex-col gap-10">
        {avisoExito ? <Aviso tono="exito">{avisoExito}</Aviso> : null}
        {errorGeneral ? <Aviso tono="peligro">{errorGeneral}</Aviso> : null}

        <SeccionPanel titulo="Programa seleccionado">
          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <CampoSelect
              etiqueta="Programa"
              value={programaId}
              disabled={cargandoPrograma || programas.length === 0}
              onChange={(e) => void cambiarPrograma(e.target.value)}
              placeholder={programas.length === 0 ? "Sin programas disponibles" : undefined}
              opciones={programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }))}
            />
            {config ? (
              <div className="flex flex-col justify-end">
                <FilaDato
                  etiqueta="Última actualización (UTC-4)"
                  valor={formatearFechaHoraUtc4(config.actualizadoEnUtc)}
                  conBorde
                  compacta
                />
              </div>
            ) : null}
          </div>
        </SeccionPanel>

        {!bloqueadoPorPermiso && programaId ? (
          <>
            <div className="grid gap-10 lg:grid-cols-2">
              <SeccionPanel titulo="Canales de notificación">
                <div className="mt-4 flex flex-col gap-4">
                  <div className="flex items-start justify-between gap-4 rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-4">
                    <div className="min-w-0 flex-1">
                      <p className="text-cuerpo font-semibold text-[var(--color-text-primary)]">
                        Correo electrónico
                      </p>
                      <p className="text-pequeno text-[var(--color-text-secondary)]">
                        Canal mínimo obligatorio para todos los hitos del programa.
                      </p>
                    </div>
                    <input
                      type="checkbox"
                      checked
                      aria-label="Correo electrónico obligatorio"
                      onChange={() => setErrorCanales(MENSAJE_CORREO_MINIMO)}
                      className="mt-1 size-5 shrink-0 cursor-pointer accent-[var(--color-bg-brand)]"
                    />
                  </div>

                  {CANALES_ADICIONALES_DISPONIBLES.map((canal) => {
                    const activo = canalesAdicionales.includes(canal.valor);
                    return (
                      <label
                        key={canal.valor}
                        className="flex cursor-pointer items-start justify-between gap-4 rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-4"
                      >
                        <div className="min-w-0 flex-1">
                          <p className="text-cuerpo font-semibold text-[var(--color-text-primary)]">
                            {canal.etiqueta}
                          </p>
                          <p className="text-pequeno text-[var(--color-text-secondary)]">
                            {canal.descripcion}
                          </p>
                        </div>
                        <input
                          type="checkbox"
                          checked={activo}
                          onChange={() => alternarCanalAdicional(canal.valor)}
                          className="mt-1 size-5 shrink-0 cursor-pointer accent-[var(--color-bg-brand)]"
                        />
                      </label>
                    );
                  })}

                  {errorCanales ? <Aviso tono="peligro">{errorCanales}</Aviso> : null}

                  <div className="flex flex-wrap gap-3">
                    <Boton
                      variante="primario"
                      cargando={guardandoCanales}
                      onClick={() => void guardarCanales()}
                    >
                      Guardar canales
                    </Boton>
                  </div>
                </div>
              </SeccionPanel>

              <SeccionPanel titulo="Recordatorios antes del vencimiento">
                <div className="mt-4 flex flex-col gap-4">
                  <Campo
                    etiqueta="Días de anticipación (separados por coma)"
                    value={diasTexto}
                    onChange={(e) => {
                      setDiasTexto(e.target.value);
                      setErrorDias(null);
                    }}
                    placeholder="Ej. 7, 2"
                    ayuda="Enteros mayores que cero. Los plazos vencen a las 23:59 (UTC-4) del día límite."
                    error={errorDias ?? undefined}
                  />
                  <div className="flex flex-wrap gap-3">
                    <Boton
                      variante="secundario"
                      cargando={guardandoDias}
                      onClick={() => void guardarRecordatorios()}
                    >
                      Guardar recordatorios
                    </Boton>
                  </div>
                </div>
              </SeccionPanel>
            </div>

            <SeccionPanel titulo="Envío masivo por ciclo en segundo plano">
              <div className="mt-4 flex flex-col gap-4">
                <p className="text-cuerpo text-[var(--color-text-secondary)]">
                  El envío masivo se procesa en segundo plano para no bloquear tu trabajo ni el de otros usuarios.
                </p>
                <div className="grid gap-4 md:grid-cols-2">
                  <CampoSelect
                    etiqueta="Ciclo del programa"
                    value={cicloId}
                    onChange={(e) => setCicloId(e.target.value)}
                    placeholder={
                      ciclosDelPrograma.length === 0
                        ? "No hay ciclos disponibles para este programa"
                        : "Selecciona un ciclo"
                    }
                    opciones={ciclosDelPrograma.map((c) => ({
                      valor: c.id,
                      etiqueta: etiquetaCicloNotificacion(c),
                    }))}
                  />
                  <CampoSelect
                    etiqueta="Hito a notificar"
                    value={hitoMasivo}
                    onChange={(e) => setHitoMasivo(e.target.value)}
                    opciones={HITOS_ENVIO_MASIVO.map((h) => ({ valor: h.valor, etiqueta: h.etiqueta }))}
                  />
                </div>
                {errorMasivo ? <Aviso tono="peligro">{errorMasivo}</Aviso> : null}
                {resultadoMasivo ? (
                  <Aviso tono="info">
                    Destinatarios evaluados: {resultadoMasivo.totalDestinatarios} · Encolados:{" "}
                    {resultadoMasivo.enviosEncolados} · Omitidos por idempotencia:{" "}
                    {resultadoMasivo.omitidosPorIdempotencia}
                  </Aviso>
                ) : null}
                <div className="flex flex-wrap gap-3">
                  <Boton
                    variante="secundario"
                    icono={<Send className="size-4" aria-hidden="true" />}
                    cargando={enviandoMasivo}
                    disabled={ciclosDelPrograma.length === 0}
                    onClick={() => void dispararEnvioMasivo()}
                  >
                    Encolar envío masivo
                  </Boton>
                </div>
              </div>
            </SeccionPanel>

            <SeccionPanel
              titulo="Trazabilidad de envíos"
              accion={
                <Boton
                  variante="terciario"
                  icono={<RefreshCw className="size-4" aria-hidden="true" />}
                  cargando={cargandoRegistros}
                  onClick={() => void recargarRegistros(filtroEstado)}
                >
                  Actualizar
                </Boton>
              }
            >
              <div className="mt-4 flex flex-col gap-6">
                <div className="max-w-[18rem]">
                  <CampoSelect
                    etiqueta="Filtrar por estado"
                    value={filtroEstado}
                    onChange={(e) =>
                      void recargarRegistros(e.target.value as EstadoEnvioNotificacion | "")
                    }
                    opciones={[
                      { valor: "", etiqueta: "Todos los estados" },
                      { valor: "PENDIENTE", etiqueta: "Pendiente" },
                      { valor: "ENTREGADO", etiqueta: "Entregado" },
                      { valor: "FALLIDO", etiqueta: "Fallido" },
                    ]}
                  />
                </div>

                {lotesConFallidos.length > 0 ? (
                  <div className="flex flex-col gap-3 rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-4">
                    <p className="text-etiqueta font-semibold text-[var(--color-text-primary)]">
                      Lotes con envíos fallidos disponibles para reintento selectivo
                    </p>
                    <ul className="flex flex-col gap-3">
                      {lotesConFallidos.map((lote) => (
                        <li
                          key={lote.loteId}
                          className="flex flex-wrap items-center justify-between gap-3 border-t border-[var(--color-border-default)] pt-3 first:border-t-0 first:pt-0"
                        >
                          <div className="text-cuerpo text-[var(--color-text-secondary)]">
                            <span className="font-semibold text-[var(--color-text-primary)]">
                              Lote {lote.loteId.slice(0, 8)}
                            </span>{" "}
                            · {lote.fallidos} fallido(s), {lote.entregados} entregado(s),{" "}
                            {lote.pendientes} pendiente(s)
                          </div>
                          <Boton
                            variante="secundario"
                            cargando={reintentandoLoteId === lote.loteId}
                            onClick={() => void reintentarFallidos(lote.loteId)}
                          >
                            Reintentar fallidos
                          </Boton>
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}

                <TablaResponsive
                  titulo="Registros de envío de notificaciones"
                  columnas={columnasRegistros}
                  filas={registros}
                  claveFila={(fila) => fila.id}
                  vacio="No hay registros de envío para los filtros seleccionados."
                />
              </div>
            </SeccionPanel>
          </>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
