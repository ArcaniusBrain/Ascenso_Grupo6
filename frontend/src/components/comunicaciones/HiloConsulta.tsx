"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { ArrowLeft, CheckCircle2, RefreshCw, Send } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Avatar } from "@/components/ui/Avatar";
import { Boton, clasesBoton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { Estado } from "@/components/ui/Estado";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import {
  cerrarConsulta,
  negociarTiempoRealBff,
  obtenerDetalleConsulta,
  responderConsulta,
} from "@/lib/comunicaciones/cliente";
import {
  MENSAJE_CONFLICTO_CONCURRENCIA,
  aplicarAvisoTiempoRealADetalle,
  etiquetaRolMensaje,
  normalizarEstadoConsulta,
  presentacionEstadoConsulta,
  resolverNombrePrograma,
  validarRespuestaConsulta,
} from "@/lib/comunicaciones/consultas";
import { formatearFechaHoraUtc4 } from "@/lib/comunicaciones/notificaciones";
import {
  crearClienteSignalRConsultas,
  type EstadoConexionTiempoReal,
} from "@/lib/comunicaciones/signalrCliente";
import type { DetalleConsultaDto } from "@/lib/contratos/s6-comunicaciones";

export interface HiloConsultaProps {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  consultaInicial: DetalleConsultaDto | null;
  errorInicial: string | null;
  mapaProgramas: Record<string, string>;
}

const ETIQUETA_CONEXION: Record<EstadoConexionTiempoReal, { texto: string; tono: "exito" | "info" | "alerta" | "neutro" }> = {
  conectado: { texto: "En tiempo real", tono: "exito" },
  conectando: { texto: "Conectando…", tono: "info" },
  reconectando: { texto: "Reconectando…", tono: "alerta" },
  degradado: { texto: "Actualización manual", tono: "neutro" },
  cerrado: { texto: "Desconectado", tono: "neutro" },
};

export function HiloConsulta({
  usuario,
  periodoActual,
  consultaInicial,
  errorInicial,
  mapaProgramas,
}: HiloConsultaProps) {
  const [consulta, setConsulta] = useState<DetalleConsultaDto | null>(consultaInicial);
  const [errorGeneral, setErrorGeneral] = useState<string | null>(errorInicial);
  const [aviso, setAviso] = useState<string | null>(null);
  const [avisoConflicto, setAvisoConflicto] = useState<string | null>(null);
  const [borrador, setBorrador] = useState<string>("");
  const [errorRespuesta, setErrorRespuesta] = useState<string | null>(null);
  const [enviando, setEnviando] = useState<boolean>(false);
  const [cerrando, setCerrando] = useState<boolean>(false);
  const [recargando, setRecargando] = useState<boolean>(false);
  const [estadoConexion, setEstadoConexion] = useState<EstadoConexionTiempoReal>("conectando");

  const roles = new Set(usuario.roles.map((r) => r.trim().toUpperCase()));
  const esCoordinador = roles.has("COORDINADOR");
  const consultaId = consulta?.consultaId ?? null;

  const recargarConversacion = useCallback(async () => {
    if (!consultaId) {
      return;
    }
    setRecargando(true);
    try {
      const actualizada = await obtenerDetalleConsulta(consultaId);
      setConsulta(actualizada);
      setErrorGeneral(null);
    } catch (err) {
      setErrorGeneral(
        err instanceof ErrorApiAscenso ? err.message : "No se pudo recargar la conversación."
      );
    } finally {
      setRecargando(false);
    }
  }, [consultaId]);

  useEffect(() => {
    if (!consultaId) {
      return;
    }
    const cliente = crearClienteSignalRConsultas({
      consultaId,
      negociar: negociarTiempoRealBff,
      alCambiarEstado: setEstadoConexion,
      alReconectar: recargarConversacion,
      alRecibirEvento: (_evento, payload) => {
        setConsulta((actual) => (actual ? aplicarAvisoTiempoRealADetalle(actual, payload) : actual));
      },
    });

    void cliente.iniciar();
    return () => {
      cliente.detener();
    };
  }, [consultaId, recargarConversacion]);

  async function manejarRespuesta(e: React.FormEvent) {
    e.preventDefault();
    if (!consulta) {
      return;
    }

    setErrorRespuesta(null);
    setAviso(null);
    setAvisoConflicto(null);

    const validacion = validarRespuestaConsulta(borrador);
    if (!validacion.valido) {
      setErrorRespuesta(validacion.error);
      return;
    }

    setEnviando(true);
    try {
      const actualizada = await responderConsulta(consulta.consultaId, {
        texto: validacion.textoLimpio,
        versionEsperada: consulta.version,
      });
      setConsulta(actualizada);
      setBorrador("");
      setAviso("Respuesta registrada en la conversación.");
    } catch (err) {
      if (err instanceof ErrorApiAscenso && err.status === 409) {
        setAvisoConflicto(MENSAJE_CONFLICTO_CONCURRENCIA);
        await recargarConversacion();
      } else {
        setErrorRespuesta(
          err instanceof ErrorApiAscenso ? err.message : "No se pudo enviar la respuesta."
        );
      }
    } finally {
      setEnviando(false);
    }
  }

  async function manejarCierre() {
    if (!consulta) {
      return;
    }
    setAviso(null);
    setAvisoConflicto(null);
    setErrorGeneral(null);
    setCerrando(true);
    try {
      const actualizada = await cerrarConsulta(consulta.consultaId, {
        versionEsperada: consulta.version,
      });
      setConsulta(actualizada);
      setAviso("La consulta quedó marcada como cerrada.");
    } catch (err) {
      if (err instanceof ErrorApiAscenso && err.status === 409) {
        setAvisoConflicto(MENSAJE_CONFLICTO_CONCURRENCIA);
        await recargarConversacion();
      } else {
        setErrorGeneral(
          err instanceof ErrorApiAscenso ? err.message : "No se pudo cerrar la consulta."
        );
      }
    } finally {
      setCerrando(false);
    }
  }

  const estadoInfo = consulta ? presentacionEstadoConsulta(consulta.estado) : null;
  const estaCerrada = consulta ? normalizarEstadoConsulta(consulta.estado) === "CERRADA" : false;
  const badgeConexion = ETIQUETA_CONEXION[estadoConexion];

  return (
    <FranjaEstado
      tono={estaCerrada ? "logrado" : "proceso"}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo={consulta ? consulta.asunto : "Consulta"}
      subtitulo={
        consulta
          ? `${resolverNombrePrograma(consulta.programaId, mapaProgramas)} · Versión ${consulta.version}`
          : "Seguimiento de conversación"
      }
      estadoBadge={estadoInfo ? <Estado texto={estadoInfo.etiqueta} tono={estadoInfo.tono} /> : undefined}
      acciones={
        <Link href="/consultas" className={clasesBoton("secundarioSobreColor")}>
          <ArrowLeft className="size-4" aria-hidden="true" />
          Volver a consultas
        </Link>
      }
    >
      <div className="flex flex-col gap-8">
        {aviso ? <Aviso tono="exito">{aviso}</Aviso> : null}
        {avisoConflicto ? <Aviso tono="alerta">{avisoConflicto}</Aviso> : null}
        {errorGeneral ? <Aviso tono="peligro">{errorGeneral}</Aviso> : null}

        {consulta ? (
          <div className="grid gap-10 lg:grid-cols-3">
            <div className="flex flex-col gap-8 lg:col-span-2">
              <SeccionPanel
                titulo="Conversación"
                accion={
                  <div className="flex flex-wrap items-center gap-3">
                    <Estado texto={badgeConexion.texto} tono={badgeConexion.tono} />
                    <Boton
                      variante="terciario"
                      icono={<RefreshCw className="size-4" aria-hidden="true" />}
                      cargando={recargando}
                      onClick={() => void recargarConversacion()}
                    >
                      Actualizar
                    </Boton>
                  </div>
                }
              >
                <ol className="mt-4 flex flex-col gap-4">
                  {consulta.mensajes.map((msg) => {
                    const rol = etiquetaRolMensaje(msg.autorRol);
                    const iniciales = rol.slice(0, 2).toUpperCase();
                    return (
                      <li
                        key={msg.mensajeId}
                        className="flex flex-col gap-3 rounded-[var(--radius-md)] border border-[var(--color-border-default)] bg-[var(--color-bg-surface)] p-4"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div className="flex items-center gap-3">
                            <Avatar iniciales={iniciales} />
                            <span className="text-etiqueta font-semibold text-[var(--color-text-primary)]">
                              {rol}
                            </span>
                          </div>
                          <span className="text-pequeno text-[var(--color-text-muted)]">
                            {formatearFechaHoraUtc4(msg.enviadoEnUtc)} (UTC-4)
                          </span>
                        </div>
                        <p className="whitespace-pre-wrap break-words text-cuerpo text-[var(--color-text-primary)]">
                          {msg.texto}
                        </p>
                      </li>
                    );
                  })}
                </ol>
              </SeccionPanel>

              {esCoordinador && !estaCerrada ? (
                <SeccionPanel titulo="Responder consulta">
                  <form onSubmit={manejarRespuesta} className="mt-4 flex flex-col gap-4">
                    <CampoArea
                      etiqueta="Tu respuesta"
                      rows={4}
                      value={borrador}
                      onChange={(e) => {
                        setBorrador(e.target.value);
                        setErrorRespuesta(null);
                      }}
                      placeholder="Escribe tu respuesta en texto plano..."
                      error={errorRespuesta ?? undefined}
                    />
                    <div className="flex flex-wrap items-center gap-3">
                      <Boton
                        variante="primario"
                        type="submit"
                        icono={<Send className="size-4" aria-hidden="true" />}
                        cargando={enviando}
                        disabled={cerrando}
                      >
                        Enviar respuesta
                      </Boton>
                      <Boton
                        variante="secundario"
                        icono={<CheckCircle2 className="size-4" aria-hidden="true" />}
                        cargando={cerrando}
                        disabled={enviando}
                        onClick={() => void manejarCierre()}
                      >
                        Cerrar consulta
                      </Boton>
                    </div>
                  </form>
                </SeccionPanel>
              ) : null}
            </div>

            <aside className="flex flex-col gap-4">
              <SeccionPanel titulo="Datos del caso">
                <div className="mt-2 flex flex-col">
                  <FilaDato
                    etiqueta="Programa"
                    valor={resolverNombrePrograma(consulta.programaId, mapaProgramas)}
                    conBorde
                    compacta
                  />
                  <FilaDato
                    etiqueta="Referencia"
                    valor={
                      consulta.sujeto
                        ? `${consulta.sujeto.tipo === "BECA" ? "Beca" : "Postulación"} · ${consulta.sujeto.referenciaId.slice(0, 8)}`
                        : "Sin sujeto (general)"
                    }
                    conBorde
                    compacta
                  />
                  <FilaDato
                    etiqueta="Creada (UTC-4)"
                    valor={formatearFechaHoraUtc4(consulta.creadaEnUtc)}
                    conBorde
                    compacta
                  />
                  <FilaDato
                    etiqueta="Actualizada (UTC-4)"
                    valor={formatearFechaHoraUtc4(consulta.actualizadaEnUtc)}
                    conBorde={Boolean(consulta.cerradaEnUtc)}
                    compacta
                  />
                  {consulta.cerradaEnUtc ? (
                    <FilaDato
                      etiqueta="Cerrada (UTC-4)"
                      valor={formatearFechaHoraUtc4(consulta.cerradaEnUtc)}
                      compacta
                    />
                  ) : null}
                </div>
              </SeccionPanel>
            </aside>
          </div>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
