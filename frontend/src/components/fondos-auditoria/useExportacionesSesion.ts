"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { descargarArchivoBff, guardarArchivoEnNavegador, llamarApiBff } from "@/lib/bff/client";
import type { ExportacionAuditoriaDto, ExportacionFinancieraDto } from "@/lib/contratos/s6-fondos-auditoria";
import {
  entradaDesdeVista,
  esperarExportacion,
  fusionarFila,
  interpretarError,
  leerRegistro,
  normalizarExportacion,
  rutaConsultaExportacion,
  solicitarExportacion,
  type AlmacenSesion,
  type EntradaRegistroExportacion,
  type ErrorExportacion,
  type EstadoExportacionVista,
  type FamiliaExportacion,
  type FilaExportacion,
} from "@/lib/fondos-auditoria/exportaciones";

const MENSAJE_ERROR_CONSULTA = "No se pudo consultar el estado de la exportación.";
const MENSAJE_ERROR_DESCARGA = "No se pudo descargar el archivo.";

function almacenSesion(): AlmacenSesion | null {
  try {
    return window.sessionStorage;
  } catch {
    return null;
  }
}

/** Normaliza el DTO de la familia indicada (los dos DTO de S6 tienen nombres distintos). */
export function normalizarSegunFamilia(dto: unknown, familia: FamiliaExportacion): EstadoExportacionVista {
  return familia === "financiero"
    ? normalizarExportacion(dto as ExportacionFinancieraDto, "financiero")
    : normalizarExportacion(dto as ExportacionAuditoriaDto, "auditoria");
}

/**
 * Exportaciones de la persona en esta pestaña (design D5): al montar retoma las del registro de la sesión, sigue cada
 * una sin bloquear la plataforma y cancela los sondeos al salir de la sección.
 */
export function useExportacionesSesion(familia: FamiliaExportacion, usuarioId: string) {
  const [filas, setFilas] = useState<FilaExportacion[]>([]);
  const [descargando, setDescargando] = useState<string | null>(null);
  const controladores = useRef(new Map<string, AbortController>());

  const seguir = useCallback(
    (entrada: EntradaRegistroExportacion) => {
      const id = entrada.exportacionId;
      controladores.current.get(id)?.abort();
      const controlador = new AbortController();
      controladores.current.set(id, controlador);

      esperarExportacion({
        consultar: async () => normalizarSegunFamilia(await llamarApiBff<unknown>(rutaConsultaExportacion(familia, id)), familia),
        alActualizar: (vista) => setFilas((actuales) => fusionarFila(actuales, { entrada, vista, error: null })),
        senal: controlador.signal,
      }).catch((err: unknown) => {
        if (controlador.signal.aborted) {
          return;
        }
        const { mensaje } = interpretarError(err, MENSAJE_ERROR_CONSULTA);
        setFilas((actuales) =>
          fusionarFila(actuales, {
            entrada,
            vista: actuales.find((f) => f.entrada.exportacionId === id)?.vista ?? null,
            error: mensaje,
          })
        );
      });
    },
    [familia]
  );

  useEffect(() => {
    const mapa = controladores.current;
    const almacen = almacenSesion();
    const entradas = almacen ? leerRegistro(almacen, usuarioId, familia) : [];
    setFilas(entradas.map((entrada) => ({ entrada, vista: null, error: null })));
    entradas.forEach(seguir);

    return () => {
      mapa.forEach((c) => c.abort());
      mapa.clear();
    };
  }, [familia, usuarioId, seguir]);

  /** Pide la exportación; si S6 la rechaza, devuelve su mensaje tal cual y no agrega fila. */
  const exportar = useCallback(
    async (solicitar: () => Promise<unknown>, mensajeGenerico: string): Promise<ErrorExportacion | null> => {
      const resultado = await solicitarExportacion({
        solicitar: async () => normalizarSegunFamilia(await solicitar(), familia),
        usuarioId,
        almacen: almacenSesion(),
        filas: [],
        mensajeGenerico,
      });
      if (!resultado.ok) {
        return resultado.error;
      }

      const entrada = entradaDesdeVista(resultado.vista, usuarioId);
      setFilas((actuales) => fusionarFila(actuales, { entrada, vista: resultado.vista, error: null }));
      if (resultado.vista.estado === "PREPARANDO") {
        seguir(entrada);
      }
      return null;
    },
    [familia, usuarioId, seguir]
  );

  /** Descarga el archivo listo; un `409`, `403` o `404` devuelve el mensaje de S6 tal cual. */
  const descargar = useCallback(async (vista: EstadoExportacionVista): Promise<ErrorExportacion | null> => {
    if (!vista.rutaArchivo) {
      return null;
    }
    setDescargando(vista.id);
    try {
      guardarArchivoEnNavegador(await descargarArchivoBff(vista.rutaArchivo, vista.nombreArchivo ?? "exportacion"));
      return null;
    } catch (err) {
      return interpretarError(err, MENSAJE_ERROR_DESCARGA);
    } finally {
      setDescargando(null);
    }
  }, []);

  return { filas, exportar, descargar, descargando };
}
