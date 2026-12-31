"use client";

import Link from "next/link";
import { useState } from "react";
import { MessageSquarePlus, RefreshCw } from "lucide-react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { FormularioNuevaConsulta } from "@/components/comunicaciones/FormularioNuevaConsulta";
import { Aviso } from "@/components/ui/Aviso";
import { Boton, clasesBoton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import { ErrorApiAscenso } from "@/lib/bff/client";
import { listarConsultas } from "@/lib/comunicaciones/cliente";
import {
  MENSAJE_SIN_CONSULTAS_PENDIENTES,
  presentacionEstadoConsulta,
  resolverNombrePrograma,
} from "@/lib/comunicaciones/consultas";
import { formatearFechaHoraUtc4 } from "@/lib/comunicaciones/notificaciones";
import type {
  BandejaConsultasPaginadaDto,
  DetalleConsultaDto,
  ReferenciaConsultaPropia,
  ResumenConsultaDto,
} from "@/lib/contratos/s6-comunicaciones";

export interface BandejaConsultasProps {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  bandejaInicial: BandejaConsultasPaginadaDto;
  errorInicial: string | null;
  referenciasPropias: ReferenciaConsultaPropia[];
  programas: Array<{ id: string; nombre: string }>;
  mapaProgramas: Record<string, string>;
}

export function BandejaConsultas({
  usuario,
  periodoActual,
  bandejaInicial,
  errorInicial,
  referenciasPropias,
  programas,
  mapaProgramas,
}: BandejaConsultasProps) {
  const [bandeja, setBandeja] = useState<BandejaConsultasPaginadaDto>(bandejaInicial);
  const [error, setError] = useState<string | null>(errorInicial);
  const [aviso, setAviso] = useState<string | null>(null);
  const [cargando, setCargando] = useState(false);
  const [panelAbierto, setPanelAbierto] = useState(false);

  const roles = new Set(usuario.roles.map((r) => r.trim().toUpperCase()));
  const puedeCrear = roles.has("POSTULANTE") || roles.has("BECARIO");

  async function cargarPagina(pagina: number) {
    setCargando(true);
    setError(null);
    try {
      const datos = await listarConsultas(pagina, bandeja.tamanoPagina);
      setBandeja(datos);
    } catch (err) {
      setError(
        err instanceof ErrorApiAscenso ? err.message : "No se pudo actualizar la bandeja de consultas."
      );
    } finally {
      setCargando(false);
    }
  }

  function manejarConsultaCreada(creada: DetalleConsultaDto) {
    setAviso("Tu consulta fue enviada y quedó en estado Abierta.");
    setBandeja((actual) => ({
      ...actual,
      total: actual.total + 1,
      items: [creada, ...actual.items.filter((i) => i.consultaId !== creada.consultaId)],
    }));
  }

  const totalPaginas = Math.max(1, Math.ceil(bandeja.total / Math.max(1, bandeja.tamanoPagina)));

  const columnas: ColumnaTabla<ResumenConsultaDto>[] = [
    {
      id: "asunto",
      encabezado: "Asunto",
      principal: true,
      celda: (fila) => <span className="whitespace-pre-wrap break-words">{fila.asunto}</span>,
    },
    {
      id: "programa",
      encabezado: "Programa",
      celda: (fila) => resolverNombrePrograma(fila.programaId, mapaProgramas),
    },
    {
      id: "referencia",
      encabezado: "Referencia",
      anchoRem: 9,
      celda: (fila) =>
        fila.sujeto
          ? `${fila.sujeto.tipo === "BECA" ? "Beca" : "Postulación"} · ${fila.sujeto.referenciaId.slice(0, 8)}`
          : "General",
    },
    {
      id: "estado",
      encabezado: "Estado",
      anchoRem: 8,
      celda: (fila) => {
        const info = presentacionEstadoConsulta(fila.estado);
        return <Estado texto={info.etiqueta} tono={info.tono} />;
      },
    },
    {
      id: "actualizada",
      encabezado: "Actualizada (UTC-4)",
      anchoRem: 11,
      celda: (fila) => formatearFechaHoraUtc4(fila.actualizadaEnUtc),
    },
  ];

  return (
    <FranjaEstado
      tono="inicio"
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Consultas"
      subtitulo="Mensajería directa en texto plano entre postulantes, becarios y coordinación."
      acciones={
        puedeCrear ? (
          <Boton
            variante="primarioSobreColor"
            icono={<MessageSquarePlus className="size-4" aria-hidden="true" />}
            onClick={() => setPanelAbierto(true)}
          >
            Nueva consulta
          </Boton>
        ) : undefined
      }
    >
      <div className="flex flex-col gap-8">
        {aviso ? <Aviso tono="exito">{aviso}</Aviso> : null}
        {error ? <Aviso tono="peligro">{error}</Aviso> : null}

        <SeccionPanel
          titulo="Bandeja de conversaciones"
          accion={
            <Boton
              variante="terciario"
              icono={<RefreshCw className="size-4" aria-hidden="true" />}
              cargando={cargando}
              onClick={() => void cargarPagina(bandeja.pagina)}
            >
              Actualizar
            </Boton>
          }
        >
          <div className="mt-4 flex flex-col gap-6">
            <TablaResponsive
              titulo="Bandeja de consultas"
              columnas={columnas}
              filas={bandeja.items}
              claveFila={(fila) => fila.consultaId}
              anchoAccionesRem={9}
              acciones={(fila) => (
                <Link
                  href={`/consultas/${encodeURIComponent(fila.consultaId)}`}
                  className={clasesBoton("terciario")}
                >
                  Ver hilo
                </Link>
              )}
              vacio={MENSAJE_SIN_CONSULTAS_PENDIENTES}
            />

            {totalPaginas > 1 ? (
              <div className="flex flex-wrap items-center justify-between gap-4 border-t border-[var(--color-border-default)] pt-4">
                <p className="text-pequeno text-[var(--color-text-secondary)]">
                  Página {bandeja.pagina} de {totalPaginas} ({bandeja.total} consultas)
                </p>
                <div className="flex flex-wrap gap-2">
                  <Boton
                    variante="secundario"
                    disabled={cargando || bandeja.pagina <= 1}
                    onClick={() => void cargarPagina(bandeja.pagina - 1)}
                  >
                    Anterior
                  </Boton>
                  <Boton
                    variante="secundario"
                    disabled={cargando || bandeja.pagina >= totalPaginas}
                    onClick={() => void cargarPagina(bandeja.pagina + 1)}
                  >
                    Siguiente
                  </Boton>
                </div>
              </div>
            ) : null}
          </div>
        </SeccionPanel>
      </div>

      {puedeCrear ? (
        <FormularioNuevaConsulta
          abierto={panelAbierto}
          onCerrar={() => setPanelAbierto(false)}
          referenciasPropias={referenciasPropias}
          programas={programas}
          onCreada={manejarConsultaCreada}
        />
      ) : null}
    </FranjaEstado>
  );
}
