"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { BarChart3, ShieldAlert } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";
import { formatearFechaCorta } from "@/lib/formato";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ReporteInstitucionalDto, TipoDesgloseInstitucional } from "@/lib/contratos/s6";
import {
  construirSolicitud,
  esperarReporte,
  interpretarError,
  mensajeVisible,
  opcionesDeValor,
  tarjetasCifras,
  type ErrorReporte,
  type UniversidadConCarreras,
} from "@/lib/reporteInstitucional";

const RUTA = "/api/v1/reportes/institucional";

const OPCIONES_DESGLOSE: { valor: TipoDesgloseInstitucional; etiqueta: string }[] = [
  { valor: "NINGUNO", etiqueta: "Vista general" },
  { valor: "PERIODO", etiqueta: "Periodo" },
  { valor: "UNIVERSIDAD", etiqueta: "Universidad" },
  { valor: "CARRERA", etiqueta: "Carrera" },
];

/**
 * Reporte consolidado institucional para Dirección (RF-34 · HU-34.1). Pide el reporte a S6, espera sin bloquear
 * la navegación (E10, FA-2) y muestra las cuatro cifras o el mensaje de S6 tal cual (E6, E8). Un solo botón primario.
 */
export function ReporteInstitucionalVista({
  usuario,
  periodos,
  periodoActual,
  universidades,
  errorCarga,
}: {
  usuario: UsuarioSesionPublico;
  periodos: string[];
  periodoActual: string | null;
  universidades: UniversidadConCarreras[];
  errorCarga?: string | null;
}) {
  const router = useRouter();
  const pathname = usePathname();
  const parametros = useSearchParams();

  const [desglose, setDesglose] = useState<TipoDesgloseInstitucional>("NINGUNO");
  const [valor, setValor] = useState("");
  const [reporte, setReporte] = useState<ReporteInstitucionalDto | null>(null);
  const [error, setError] = useState<ErrorReporte | null>(null);
  const [enviando, setEnviando] = useState(false);
  const espera = useRef<AbortController | null>(null);

  const opciones = opcionesDeValor(desglose, periodos, universidades);

  function esperar(solicitudId: string) {
    espera.current?.abort();
    const controlador = new AbortController();
    espera.current = controlador;

    esperarReporte({
      solicitudId,
      senal: controlador.signal,
      consultar: (id) => llamarApiBff<ReporteInstitucionalDto>(`${RUTA}/${id}`),
      alActualizar: setReporte,
    }).catch((err: unknown) => {
      if (!controlador.signal.aborted) {
        setError(interpretarError(err));
      }
    });
  }

  // Al volver a la sección se retoma la última solicitud (design D3); al salir se cancela el sondeo.
  useEffect(() => {
    const solicitudId = parametros.get("solicitud");
    if (solicitudId) {
      esperar(solicitudId);
    }
    return () => espera.current?.abort();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  async function generar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError(null);
    setEnviando(true);
    try {
      const creado = await llamarApiBff<ReporteInstitucionalDto>(RUTA, {
        method: "POST",
        body: construirSolicitud(desglose, valor),
      });
      setReporte(creado);
      router.replace(`${pathname}?solicitud=${creado.solicitudId}`, { scroll: false });
      esperar(creado.solicitudId);
    } catch (err) {
      setReporte(null);
      setError(interpretarError(err));
    } finally {
      setEnviando(false);
    }
  }

  const mensaje = reporte ? mensajeVisible(reporte, universidades) : null;
  const tarjetas = reporte ? tarjetasCifras(reporte) : [];
  const requiereValor = desglose !== "NINGUNO";

  return (
    <FranjaEstado
      tono={reporte?.estado === "LISTO" ? "logrado" : "proceso"}
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Reporte institucional"
      estadoBadge={<Estado texto="Solo Dirección (RF-34)" tono="acento" />}
      subtitulo="Vista general de todos los programas: postulantes, becarios activos, presupuesto gestionado y desembolsado, con desglose por periodo, universidad o carrera."
    >
      <div className="flex flex-col gap-8">
        {errorCarga ? <Aviso tono="alerta">{errorCarga}</Aviso> : null}

        <SeccionPanel titulo="Desglose">
          <form onSubmit={generar} className="grid grid-cols-1 items-end gap-4 py-4 md:grid-cols-[1fr_1fr_auto]">
            <CampoSelect
              etiqueta="Desglosar por"
              opciones={OPCIONES_DESGLOSE}
              value={desglose}
              onChange={(ev) => {
                setDesglose(ev.target.value as TipoDesgloseInstitucional);
                setValor("");
              }}
            />
            <CampoSelect
              etiqueta="Valor"
              opciones={opciones}
              placeholder={requiereValor ? "Selecciona un valor" : "No aplica"}
              value={valor}
              disabled={!requiereValor}
              required={requiereValor}
              onChange={(ev) => setValor(ev.target.value)}
            />
            <Boton type="submit" variante="primario" cargando={enviando} disabled={requiereValor && !valor}>
              Generar reporte
            </Boton>
          </form>
        </SeccionPanel>

        {error ? (
          <Aviso tono={error.accesoDenegado ? "peligro" : "alerta"} titulo={error.accesoDenegado ? "Acceso denegado" : undefined}>
            <span className="inline-flex items-center gap-2">
              {error.accesoDenegado ? <ShieldAlert className="size-4" aria-hidden="true" /> : null}
              {error.mensaje}
            </span>
          </Aviso>
        ) : null}

        {!reporte && !error ? (
          <SeccionPanel titulo="Cifras">
            <div className="flex items-center gap-3 py-8 text-cuerpo text-[var(--color-text-secondary)]">
              <BarChart3 className="size-5 text-[var(--color-icon-muted)]" aria-hidden="true" />
              <span>Elige el desglose y genera el reporte consolidado.</span>
            </div>
          </SeccionPanel>
        ) : null}

        {reporte && !error ? (
          <SeccionPanel
            titulo="Cifras"
            accion={
              reporte.cifras ? (
                <span className="text-pequeno text-[var(--color-text-muted)]">
                  Actualizado {formatearFechaCorta(reporte.cifras.actualizadoEnUtc)}
                </span>
              ) : undefined
            }
          >
            <div className="flex flex-col gap-4 py-4">
              {reporte.estado === "PREPARANDO" ? <Aviso tono="info">{mensaje}</Aviso> : null}
              {reporte.estado === "FALLIDO" ? <Aviso tono="peligro">{mensaje}</Aviso> : null}
              {reporte.estado === "LISTO" && mensaje ? <Aviso tono="info">{mensaje}</Aviso> : null}

              {tarjetas.length > 0 ? (
                <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
                  {tarjetas.map((t) => (
                    <div key={t.id} className="rounded-[var(--radius-md)] border border-[var(--color-border-default)] p-4">
                      <p className="text-pequeno text-[var(--color-text-muted)]">{t.etiqueta}</p>
                      {t.noAplica ? (
                        <p className="pt-2 text-cuerpo text-[var(--color-text-muted)]">{t.valor}</p>
                      ) : (
                        <p className="font-display text-[1.75rem] font-bold text-[var(--color-text-primary)]">{t.valor}</p>
                      )}
                    </div>
                  ))}
                </div>
              ) : null}
            </div>
          </SeccionPanel>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
