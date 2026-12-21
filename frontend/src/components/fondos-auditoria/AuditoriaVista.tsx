"use client";

import { useState, type FormEvent } from "react";
import { FileDown, ShieldAlert } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { ExportacionesSesion } from "@/components/fondos-auditoria/ExportacionesSesion";
import { useExportacionesSesion } from "@/components/fondos-auditoria/useExportacionesSesion";
import { llamarApiBff } from "@/lib/bff/client";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { FormatoExportacion, TipoExportacionAuditoria } from "@/lib/contratos/s6-fondos-auditoria";
import {
  construirSolicitudAuditoria,
  etiquetaTipoAuditoria,
  MENSAJE_ERROR_EXPORTAR,
  MENSAJE_SIN_EXPORTACIONES,
  nombrePrograma,
  OPCIONES_INFORMACION,
  opcionesPrograma,
  RUTA_EXPORTACIONES_AUDITORIA,
  VALOR_TODOS_LOS_PROGRAMAS,
} from "@/lib/fondos-auditoria/auditoria";
import { OPCIONES_FORMATO, type ErrorExportacion, type EstadoExportacionVista } from "@/lib/fondos-auditoria/exportaciones";

/**
 * Exportación para auditoría (RF-36 · HU-36.1): Dirección elige qué exportar, el alcance y el formato, y descarga el
 * archivo cuando S6 lo termina, sin bloquear la plataforma. Sin OTP (Anexo A HU-36.1). Un solo botón primario.
 */
export function AuditoriaVista({
  usuario,
  periodoActual,
  programas,
  errorProgramas,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  programas: { id: string; nombre: string }[];
  errorProgramas: string | null;
}) {
  const [tipo, setTipo] = useState<TipoExportacionAuditoria>("USO_FONDOS");
  const [programa, setPrograma] = useState(VALOR_TODOS_LOS_PROGRAMAS);
  const [formato, setFormato] = useState<FormatoExportacion>("CSV");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<ErrorExportacion | null>(null);
  const { filas, exportar, descargar, descargando } = useExportacionesSesion("auditoria", usuario.usuarioId);

  async function exportarAuditoria(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setError(null);
    setEnviando(true);
    try {
      setError(
        await exportar(
          () =>
            llamarApiBff(RUTA_EXPORTACIONES_AUDITORIA, {
              method: "POST",
              body: construirSolicitudAuditoria(tipo, programa, formato),
            }),
          MENSAJE_ERROR_EXPORTAR
        )
      );
    } finally {
      setEnviando(false);
    }
  }

  async function descargarArchivo(vista: EstadoExportacionVista) {
    setError(await descargar(vista));
  }

  return (
    <FranjaEstado
      tono="inicio"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Exportación para auditoría"
      estadoBadge={<Estado texto="Solo Dirección (RF-36)" tono="acento" />}
      subtitulo="Uso de los fondos y registro de decisiones para entes reguladores o auditorías externas."
    >
      <div className="flex flex-col gap-10">
        {errorProgramas ? <Aviso tono="alerta">{errorProgramas}</Aviso> : null}

        <SeccionPanel titulo="Qué exportar">
          <form
            onSubmit={exportarAuditoria}
            className="grid grid-cols-1 items-end gap-4 py-4 md:grid-cols-3 xl:grid-cols-[1fr_1fr_1fr_auto]"
          >
            <CampoSelect
              etiqueta="Información"
              opciones={OPCIONES_INFORMACION}
              value={tipo}
              onChange={(ev) => setTipo(ev.target.value as TipoExportacionAuditoria)}
            />
            <CampoSelect
              etiqueta="Programa"
              opciones={opcionesPrograma(programas)}
              value={programa}
              onChange={(ev) => setPrograma(ev.target.value)}
            />
            <CampoSelect
              etiqueta="Formato"
              opciones={OPCIONES_FORMATO}
              value={formato}
              onChange={(ev) => setFormato(ev.target.value as FormatoExportacion)}
            />
            <Boton
              type="submit"
              variante="primario"
              cargando={enviando}
              icono={<FileDown className="size-4" aria-hidden="true" />}
              className="md:col-span-3 md:justify-self-start xl:col-span-1"
            >
              Exportar
            </Boton>
          </form>

          {error ? (
            <Aviso tono={error.accesoDenegado ? "peligro" : "alerta"} titulo={error.accesoDenegado ? "Acceso denegado" : undefined}>
              <span className="inline-flex items-center gap-2">
                {error.accesoDenegado ? <ShieldAlert className="size-4 shrink-0" aria-hidden="true" /> : null}
                {error.mensaje}
              </span>
            </Aviso>
          ) : null}
        </SeccionPanel>

        <SeccionPanel titulo="Exportaciones de esta sesión">
          <div className="py-4">
            <ExportacionesSesion
              filas={filas}
              vacio={MENSAJE_SIN_EXPORTACIONES}
              descargando={descargando}
              onDescargar={descargarArchivo}
              columnasExtra={[
                {
                  id: "informacion",
                  encabezado: "Información",
                  anchoRem: 12,
                  celda: (f) => etiquetaTipoAuditoria(f.entrada.tipo),
                },
                {
                  id: "programa",
                  encabezado: "Programa",
                  anchoRem: 12,
                  celda: (f) => nombrePrograma(programas, f.entrada.programaId),
                },
              ]}
            />
          </div>
        </SeccionPanel>
      </div>
    </FranjaEstado>
  );
}
