"use client";

import { useRef, useState, type ChangeEvent, type FormEvent } from "react";
import Link from "next/link";
import { Download, ShieldCheck, Upload } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton, clasesBoton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { CampoFecha } from "@/components/ui/CampoFecha";
import { Estado } from "@/components/ui/Estado";
import { Modal } from "@/components/ui/Modal";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { FilaDato, SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import {
  anularNoElegibleBff,
  cargarDocumentoBff,
  listarDocumentosPostulacionBff,
  obtenerEnlaceDescargaDocumentoBff,
  obtenerPostulacionBff,
  rechazarDocumentoBff,
  retirarPostulacionBff,
  verificarElegibilidadBff,
  type DocumentoCargadoDto,
  type ListaDocumentosPostulacionDto,
  type PostulacionDto,
  type VerificacionElegibilidadResultadoDto,
} from "@/lib/contratos/s3";
import { formatearMoneda } from "@/lib/formato";
import {
  archivoACargarDocumentoRequest,
  estadoDocumentoVisual,
  estadoPostulacionVisual,
  etiquetaCondicionMatricula,
  etiquetaMotivoRetiro,
  fechaLimiteVencidaUtc4,
  formatearFechaLimiteUtc4,
  formatearMarcaTiempoUtc4,
  hoyIsoUtc4,
  identificadorCortoPostulante,
  MENSAJE_ERROR_CARGA_DOCUMENTO,
  MENSAJE_RETIRO_EN_EVALUACION,
  puedeAnularNoElegible,
  puedeCargarDocumento,
  puedeRechazarDocumento,
  puedeRetirarPostulacion,
  puedeVerificarElegibilidad,
  tonoFranjaPostulacion,
  validarAnulacionNoElegible,
  validarRechazoDocumento,
} from "@/lib/postulaciones/presentacion";

export function DetallePostulacion({
  usuario,
  periodoActual,
  postulacionInicial,
  documentosIniciales,
  nombrePrograma,
  nombreUniversidad,
  esCoordinador,
  esPostulante,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  postulacionInicial: PostulacionDto;
  documentosIniciales: ListaDocumentosPostulacionDto | null;
  nombrePrograma: string;
  nombreUniversidad: string;
  esCoordinador: boolean;
  esPostulante: boolean;
}) {
  const [postulacion, setPostulacion] = useState<PostulacionDto>(postulacionInicial);
  const [listaDocs, setListaDocs] = useState<ListaDocumentosPostulacionDto | null>(documentosIniciales);
  const [avisoGlobal, setAvisoGlobal] = useState<{ tono: "exito" | "info" | "alerta" | "peligro"; texto: string } | null>(null);

  // Carga / descarga de documentos
  const inputArchivoRef = useRef<HTMLInputElement | null>(null);
  const [documentoParaCargar, setDocumentoParaCargar] = useState<DocumentoCargadoDto | null>(null);
  const [cargandoDocId, setCargandoDocId] = useState<string | null>(null);
  const [descargandoDocId, setDescargandoDocId] = useState<string | null>(null);

  // Rechazo de documento (coordinador)
  const [documentoRechazo, setDocumentoRechazo] = useState<DocumentoCargadoDto | null>(null);
  const [motivoRechazo, setMotivoRechazo] = useState("");
  const [fechaLimiteRechazo, setFechaLimiteRechazo] = useState("");
  const [errorRechazo, setErrorRechazo] = useState<string | null>(null);
  const [rechazando, setRechazando] = useState(false);

  // Verificación y anulación de elegibilidad
  const [verificando, setVerificando] = useState(false);
  const [ultimoResultadoVerificacion, setUltimoResultadoVerificacion] =
    useState<VerificacionElegibilidadResultadoDto | null>(null);
  const [panelAnularAbierto, setPanelAnularAbierto] = useState(false);
  const [justificacionAnular, setJustificacionAnular] = useState("");
  const [errorAnular, setErrorAnular] = useState<string | null>(null);
  const [anulando, setAnulando] = useState(false);

  // Retiro voluntario con Modal de confirmación (postulante)
  const [modalRetiroAbierto, setModalRetiroAbierto] = useState(false);
  const [justificacionRetiro, setJustificacionRetiro] = useState("");
  const [retirando, setRetirando] = useState(false);

  const hoyUtc4 = hoyIsoUtc4();
  const documentos = listaDocs?.documentos ?? postulacion.documentos;
  const visualEstado = estadoPostulacionVisual(postulacion.estado);

  async function recargarTodo() {
    const [nuevaPostulacion, nuevosDocs] = await Promise.all([
      obtenerPostulacionBff(postulacion.id),
      listarDocumentosPostulacionBff(postulacion.id),
    ]);
    setPostulacion(nuevaPostulacion);
    setListaDocs(nuevosDocs);
  }

  function iniciarCargaDocumento(doc: DocumentoCargadoDto) {
    setDocumentoParaCargar(doc);
    if (inputArchivoRef.current) {
      inputArchivoRef.current.value = "";
      inputArchivoRef.current.click();
    }
  }

  async function manejarSeleccionArchivo(e: ChangeEvent<HTMLInputElement>) {
    const archivo = e.target.files?.[0];
    const objetivo = documentoParaCargar;
    setDocumentoParaCargar(null);
    if (!archivo || !objetivo) {
      return;
    }

    setCargandoDocId(objetivo.id);
    setAvisoGlobal(null);
    try {
      const payload = await archivoACargarDocumentoRequest(archivo);
      const resultado = await cargarDocumentoBff(postulacion.id, objetivo.id, payload);
      await recargarTodo();
      setAvisoGlobal({
        tono: resultado.completa ? "exito" : "info",
        texto: resultado.mensajeEstado,
      });
    } catch (err) {
      setAvisoGlobal({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : MENSAJE_ERROR_CARGA_DOCUMENTO,
      });
    } finally {
      setCargandoDocId(null);
    }
  }

  async function manejarDescarga(doc: DocumentoCargadoDto) {
    setDescargandoDocId(doc.id);
    setAvisoGlobal(null);
    try {
      const enlace = await obtenerEnlaceDescargaDocumentoBff(postulacion.id, doc.id);
      window.open(enlace.urlTemporal, "_blank", "noopener,noreferrer");
    } catch (err) {
      setAvisoGlobal({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : "No se pudo obtener el enlace de descarga.",
      });
    } finally {
      setDescargandoDocId(null);
    }
  }

  function abrirPanelRechazo(doc: DocumentoCargadoDto) {
    setDocumentoRechazo(doc);
    setMotivoRechazo("");
    setFechaLimiteRechazo("");
    setErrorRechazo(null);
  }

  async function manejarRechazoDocumento(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (!documentoRechazo) {
      return;
    }
    const errValidacion = validarRechazoDocumento(motivoRechazo, fechaLimiteRechazo);
    if (errValidacion) {
      setErrorRechazo(errValidacion);
      return;
    }

    setRechazando(true);
    setErrorRechazo(null);
    try {
      await rechazarDocumentoBff(postulacion.id, documentoRechazo.id, {
        motivo: motivoRechazo.trim(),
        fechaLimiteResubida: fechaLimiteRechazo,
      });
      await recargarTodo();
      setDocumentoRechazo(null);
      setAvisoGlobal({ tono: "alerta", texto: "Documento rechazado. Se registró el motivo y la fecha límite UTC-4." });
    } catch (err) {
      setErrorRechazo(err instanceof ErrorApiAscenso ? err.message : "No se pudo rechazar el documento.");
    } finally {
      setRechazando(false);
    }
  }

  async function manejarVerificarElegibilidad() {
    setVerificando(true);
    setAvisoGlobal(null);
    try {
      const resultado = await verificarElegibilidadBff(postulacion.id);
      setUltimoResultadoVerificacion(resultado);
      await recargarTodo();
      setAvisoGlobal({
        tono: resultado.elegible ? "exito" : resultado.pendientePromedio ? "info" : "alerta",
        texto:
          resultado.mensajeInformativo ??
          (resultado.elegible
            ? "La postulación superó la verificación básica y pasó a En evaluación."
            : "Verificación completada. Revisa el detalle de elegibilidad."),
      });
    } catch (err) {
      setAvisoGlobal({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : "No se pudo ejecutar la verificación.",
      });
    } finally {
      setVerificando(false);
    }
  }

  async function manejarAnularNoElegible(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const errValidacion = validarAnulacionNoElegible(justificacionAnular);
    if (errValidacion) {
      setErrorAnular(errValidacion);
      return;
    }

    setAnulando(true);
    setErrorAnular(null);
    try {
      await anularNoElegibleBff(postulacion.id, { justificacion: justificacionAnular.trim() });
      await recargarTodo();
      setPanelAnularAbierto(false);
      setJustificacionAnular("");
      setAvisoGlobal({
        tono: "exito",
        texto: "Resultado No elegible anulado con justificación. La postulación pasó a En evaluación.",
      });
    } catch (err) {
      setErrorAnular(err instanceof ErrorApiAscenso ? err.message : "No se pudo anular el resultado.");
    } finally {
      setAnulando(false);
    }
  }

  async function manejarConfirmarRetiro() {
    setRetirando(true);
    setAvisoGlobal(null);
    try {
      await retirarPostulacionBff(postulacion.id, {
        confirmado: true,
        justificacion: justificacionRetiro.trim() || null,
      });
      await recargarTodo();
      setModalRetiroAbierto(false);
      setJustificacionRetiro("");
      setAvisoGlobal({
        tono: "info",
        texto: "Tu postulación fue retirada voluntariamente y se conserva en el historial.",
      });
    } catch (err) {
      setModalRetiroAbierto(false);
      setAvisoGlobal({
        tono: "peligro",
        texto: err instanceof ErrorApiAscenso ? err.message : "No se pudo retirar la postulación.",
      });
    } finally {
      setRetirando(false);
    }
  }

  const columnasDocumentos: ColumnaTabla<DocumentoCargadoDto>[] = [
    {
      id: "nombre",
      encabezado: "Documento",
      principal: true,
      celda: (d) => (
        <div className="flex flex-col gap-1">
          <span>
            {d.nombre}{" "}
            <span className="text-pequeno font-normal text-[var(--color-text-muted)]">
              ({d.obligatorio ? "Obligatorio" : "Opcional"})
            </span>
          </span>
          {d.nombreArchivoOriginal ? (
            <span className="text-pequeno font-normal text-[var(--color-text-muted)]">
              Archivo: {d.nombreArchivoOriginal}
            </span>
          ) : null}
          {d.estado === "Rechazado" && d.motivoRechazo ? (
            <span className="text-pequeno font-medium text-[var(--color-text-danger)]">
              Motivo rechazo: {d.motivoRechazo}
              {d.fechaLimiteResubida
                ? ` · Límite: ${formatearFechaLimiteUtc4(d.fechaLimiteResubida)}`
                : ""}
            </span>
          ) : null}
        </div>
      ),
    },
    {
      id: "estado",
      encabezado: "Estado",
      anchoRem: 9,
      celda: (d) => {
        const visual = estadoDocumentoVisual(d.estado);
        return <Estado texto={visual.texto} tono={visual.tono} />;
      },
    },
  ];

  const motivoNoElegibilidad =
    postulacion.motivoNoElegibilidad ?? ultimoResultadoVerificacion?.motivoNoElegibilidad ?? null;

  return (
    <FranjaEstado
      tono={tonoFranjaPostulacion(postulacion.estado)}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo={nombrePrograma}
      subtitulo={`Periodo ${postulacion.codigoPeriodo} · ${
        esCoordinador ? `${identificadorCortoPostulante(postulacion.postulanteId)} · ` : ""
      }Enviada el ${formatearMarcaTiempoUtc4(postulacion.fechaPostulacionUtc)}`}
      estadoBadge={<Estado texto={visualEstado.texto} tono={visualEstado.tono} />}
      acciones={
        <Link href="/postulaciones" className={clasesBoton("secundarioSobreColor")}>
          Volver a postulaciones
        </Link>
      }
    >
      <div className="flex flex-col gap-10">
        <input
          ref={inputArchivoRef}
          type="file"
          className="hidden"
          onChange={(e) => void manejarSeleccionArchivo(e)}
        />

        {avisoGlobal ? <Aviso tono={avisoGlobal.tono}>{avisoGlobal.texto}</Aviso> : null}

        <SeccionPanel titulo="Perfil capturado al postular">
          <div className="pt-2">
            <FilaDato etiqueta="Universidad aliada" valor={nombreUniversidad} conBorde />
            <FilaDato etiqueta="Carrera" valor={postulacion.copiaPerfil.carrera} conBorde />
            <FilaDato
              etiqueta="Condición de matrícula"
              valor={etiquetaCondicionMatricula(postulacion.copiaPerfil.condicion)}
              conBorde
            />
            <FilaDato etiqueta="Periodo académico" valor={postulacion.copiaPerfil.periodoActual} conBorde />
            {postulacion.copiaPerfil.datosSocioeconomicos ? (
              <>
                <FilaDato
                  etiqueta="Ingreso familiar declarado"
                  valor={formatearMoneda(
                    postulacion.copiaPerfil.datosSocioeconomicos.ingresoFamiliar,
                    postulacion.copiaPerfil.datosSocioeconomicos.monedaIngreso
                  )}
                  conBorde
                />
                <FilaDato
                  etiqueta="Composición familiar"
                  valor={`${postulacion.copiaPerfil.datosSocioeconomicos.composicionFamiliar} integrantes`}
                  conBorde
                />
              </>
            ) : null}
          </div>
        </SeccionPanel>

        <SeccionPanel titulo="Documentos de soporte">
          <div className="flex flex-col gap-4 pt-3">
            {listaDocs ? (
              <Aviso tono={listaDocs.completa ? "exito" : "alerta"}>{listaDocs.mensajeEstado}</Aviso>
            ) : null}

            <TablaResponsive
              titulo="Documentos de la postulación"
              columnas={columnasDocumentos}
              filas={documentos}
              claveFila={(d) => d.id}
              vacio="Esta convocatoria no requiere documentos adicionales."
              anchoAccionesRem={15}
              acciones={(d) => {
                const vencido =
                  d.estado === "Rechazado" && fechaLimiteVencidaUtc4(d.fechaLimiteResubida, hoyUtc4);
                const mostrarCargar = esPostulante && puedeCargarDocumento(postulacion.estado, d);
                const mostrarRechazar = esCoordinador && puedeRechazarDocumento(postulacion.estado, d);
                const mostrarDescargar = Boolean(d.nombreArchivoOriginal && d.cargadoEnUtc);

                return (
                  <div className="flex flex-wrap justify-end gap-2">
                    {mostrarDescargar ? (
                      <Boton
                        variante="terciario"
                        cargando={descargandoDocId === d.id}
                        onClick={() => void manejarDescarga(d)}
                        icono={<Download className="size-4" aria-hidden="true" />}
                      >
                        Descargar
                      </Boton>
                    ) : null}

                    {mostrarCargar ? (
                      <Boton
                        variante="secundario"
                        disabled={vencido || cargandoDocId !== null}
                        cargando={cargandoDocId === d.id}
                        onClick={() => iniciarCargaDocumento(d)}
                        icono={<Upload className="size-4" aria-hidden="true" />}
                      >
                        {d.estado === "Rechazado" ? "Volver a subir" : "Cargar"}
                      </Boton>
                    ) : null}

                    {mostrarRechazar ? (
                      <Boton variante="secundario" onClick={() => abrirPanelRechazo(d)}>
                        Rechazar
                      </Boton>
                    ) : null}
                  </div>
                );
              }}
            />
          </div>
        </SeccionPanel>

        <SeccionPanel
          titulo="Verificación de elegibilidad"
          accion={
            <div className="flex flex-wrap gap-2">
              {puedeVerificarElegibilidad(postulacion.estado) && (esCoordinador || esPostulante) ? (
                <Boton
                  variante="primario"
                  cargando={verificando}
                  onClick={() => void manejarVerificarElegibilidad()}
                  icono={<ShieldCheck className="size-4" aria-hidden="true" />}
                >
                  Verificar elegibilidad
                </Boton>
              ) : null}
              {esCoordinador && puedeAnularNoElegible(postulacion.estado) ? (
                <Boton variante="secundario" onClick={() => setPanelAnularAbierto(true)}>
                  Anular No elegible
                </Boton>
              ) : null}
            </div>
          }
        >
          <div className="flex flex-col gap-4 pt-3">
            {postulacion.estado === "NoElegible" && motivoNoElegibilidad ? (
              <Aviso tono="alerta" titulo="Motivo de no elegibilidad">
                <div className="flex flex-col gap-2">
                  <p>{motivoNoElegibilidad.resumen}</p>
                  {motivoNoElegibilidad.criteriosIncumplidos.length > 0 ? (
                    <ul className="list-disc pl-5">
                      {motivoNoElegibilidad.criteriosIncumplidos.map((item, idx) => (
                        <li key={`incumplido-${idx}`}>{item}</li>
                      ))}
                    </ul>
                  ) : null}
                </div>
              </Aviso>
            ) : ultimoResultadoVerificacion?.pendientePromedio ? (
              <Aviso tono="info">
                {ultimoResultadoVerificacion.mensajeInformativo ??
                  "Verificación pendiente de promedio certificado."}
              </Aviso>
            ) : (
              <p className="py-2 text-cuerpo text-[var(--color-text-secondary)]">
                Estado actual: <strong>{visualEstado.texto}</strong>.
              </p>
            )}
          </div>
        </SeccionPanel>

        {esPostulante || postulacion.estado === "Retirada" ? (
          <SeccionPanel titulo="Retiro de postulación">
            <div className="flex flex-col gap-4 pt-3">
              {postulacion.estado === "Retirada" ? (
                <div>
                  <FilaDato
                    etiqueta="Fecha de retiro (UTC-4)"
                    valor={formatearMarcaTiempoUtc4(postulacion.fechaRetiroUtc)}
                    conBorde
                  />
                  <FilaDato
                    etiqueta="Motivo"
                    valor={etiquetaMotivoRetiro(postulacion.motivoRetiro)}
                    conBorde
                  />
                  {postulacion.justificacionRetiro ? (
                    <FilaDato etiqueta="Observación" valor={postulacion.justificacionRetiro} conBorde />
                  ) : null}
                </div>
              ) : esPostulante && puedeRetirarPostulacion(postulacion.estado) ? (
                <div className="flex flex-col items-start gap-3">
                  <p className="text-cuerpo text-[var(--color-text-secondary)]">
                    Puedes retirar voluntariamente esta postulación antes de que pase a evaluación.
                  </p>
                  <Boton variante="peligro" onClick={() => setModalRetiroAbierto(true)}>
                    Retirar postulación
                  </Boton>
                </div>
              ) : esPostulante && postulacion.estado === "EnEvaluacion" ? (
                <Aviso tono="info">{MENSAJE_RETIRO_EN_EVALUACION}</Aviso>
              ) : null}
            </div>
          </SeccionPanel>
        ) : null}
      </div>

      {/* Panel lateral: rechazar documento (coordinador, HU-03.2) */}
      <PanelLateral
        abierto={Boolean(documentoRechazo)}
        onCerrar={() => setDocumentoRechazo(null)}
        bloquearCierre={rechazando}
        antetitulo="RF-03 · Revisión documental"
        titulo="Rechazar documento"
        descripcion={documentoRechazo ? `Documento: ${documentoRechazo.nombre}` : undefined}
      >
        <form onSubmit={manejarRechazoDocumento} className="flex flex-col gap-5" noValidate>
          {errorRechazo ? <Aviso tono="peligro">{errorRechazo}</Aviso> : null}
          <CampoArea
            etiqueta="Motivo del rechazo"
            placeholder="Describe con claridad qué debe corregir la persona postulante"
            value={motivoRechazo}
            onChange={(e) => setMotivoRechazo(e.target.value)}
            disabled={rechazando}
          />
          <CampoFecha
            etiqueta="Fecha límite para volver a subir (hasta 23:59 UTC-4)"
            value={fechaLimiteRechazo}
            onChange={(e) => setFechaLimiteRechazo(e.target.value)}
            disabled={rechazando}
          />
          <div className="flex flex-wrap justify-end gap-3 pt-2">
            <Boton variante="secundario" onClick={() => setDocumentoRechazo(null)} disabled={rechazando}>
              Cancelar
            </Boton>
            <Boton type="submit" variante="peligro" cargando={rechazando}>
              Confirmar rechazo
            </Boton>
          </div>
        </form>
      </PanelLateral>

      {/* Panel lateral: anular NoElegible (coordinador, HU-04.2) */}
      <PanelLateral
        abierto={panelAnularAbierto}
        onCerrar={() => setPanelAnularAbierto(false)}
        bloquearCierre={anulando}
        antetitulo="RF-04 · Caso límite"
        titulo="Anular resultado No elegible"
        descripcion="Esta decisión quedará registrada de forma inmutable y moverá la postulación a En evaluación."
      >
        <form onSubmit={manejarAnularNoElegible} className="flex flex-col gap-5" noValidate>
          {errorAnular ? <Aviso tono="peligro">{errorAnular}</Aviso> : null}
          <CampoArea
            etiqueta="Justificación obligatoria"
            placeholder="Explica la razón por la que corresponde habilitar la evaluación"
            value={justificacionAnular}
            onChange={(e) => setJustificacionAnular(e.target.value)}
            disabled={anulando}
          />
          <div className="flex flex-wrap justify-end gap-3 pt-2">
            <Boton variante="secundario" onClick={() => setPanelAnularAbierto(false)} disabled={anulando}>
              Cancelar
            </Boton>
            <Boton type="submit" variante="primario" cargando={anulando}>
              Confirmar anulación
            </Boton>
          </div>
        </form>
      </PanelLateral>

      {/* Modal de confirmación explícita para retiro voluntario (postulante, HU-05.1) */}
      <Modal
        abierto={modalRetiroAbierto}
        onCerrar={() => {
          if (!retirando) {
            setModalRetiroAbierto(false);
          }
        }}
        titulo="Confirmar retiro de postulación"
        descripcion="Al confirmar, tu postulación pasará a estado Retirada y se conservará en el historial con la fecha actual."
      >
        <div className="flex flex-col gap-5">
          <CampoArea
            etiqueta="Motivo u observación (opcional)"
            rows={3}
            value={justificacionRetiro}
            onChange={(e) => setJustificacionRetiro(e.target.value)}
            disabled={retirando}
          />
          <div className="flex flex-wrap justify-end gap-3">
            <Boton
              variante="secundario"
              onClick={() => setModalRetiroAbierto(false)}
              disabled={retirando}
            >
              Cancelar
            </Boton>
            <Boton variante="peligro" cargando={retirando} onClick={() => void manejarConfirmarRetiro()}>
              Sí, retirar postulación
            </Boton>
          </div>
        </div>
      </Modal>
    </FranjaEstado>
  );
}
