"use client";

import Link from "next/link";
import { useState } from "react";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { SelectorPrograma } from "@/components/becas/SelectorPrograma";
import { ModalGenerarOferta } from "@/components/ofertas/ModalGenerarOferta";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive } from "@/components/ui/TablaResponsive";
import { accionCandidata, cifrasBandeja, nombreCandidata, situacionCandidata } from "@/lib/ofertas/situacion";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ProgramaDetalleDto } from "@/lib/contratos/s2";
import type { PostulacionCandidataDto } from "@/lib/contratos/s4-ofertas";

/** Texto de interfaz: las selecciones llegan de S3 (H5). */
const AVISO_DEPENDENCIA_S3 =
  "Las postulaciones seleccionadas llegan desde Postulación y Evaluación. La lista de espera (HU-15.2) se mostrará allí cuando esté disponible.";

function Cifra({ etiqueta, valor, detalle }: { etiqueta: string; valor: number; detalle: string }) {
  return (
    <div className="flex flex-col gap-1">
      <span className="text-etiqueta font-medium text-[var(--color-text-on-brand-muted)]">{etiqueta}</span>
      <span className="font-display text-[2.25rem] font-bold leading-[2.625rem] tracking-[-0.02em] text-white xl:text-display xl:leading-[3rem]">
        {valor}
      </span>
      <span className="text-pequeno text-[var(--color-text-on-brand-muted)]">{detalle}</span>
    </div>
  );
}

/**
 * Bandeja «Ofertas» del coordinador (HU-15.1 flujo pasos 1 a 3, HU-15.2; molde Figma 07, nodo 16:268): las
 * postulaciones seleccionadas del programa con la situación de su oferta y «Generar oferta» por fila. El único botón
 * primario de la vista es el de confirmar dentro del modal.
 */
export function BandejaOfertasCoordinador({
  usuario,
  periodoActual,
  programas,
  programaId,
  candidatas,
  errorCandidatas,
  programa,
  errorPrograma,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  programas: { id: string; nombre: string }[];
  programaId: string | null;
  candidatas: PostulacionCandidataDto[];
  errorCandidatas: string | null;
  programa: ProgramaDetalleDto | null;
  errorPrograma: string | null;
}) {
  const [seleccionada, setSeleccionada] = useState<PostulacionCandidataDto | null>(null);
  const cifras = cifrasBandeja(candidatas);
  const nombrePrograma = programas.find((p) => p.id === programaId)?.nombre ?? null;

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Ofertas"
      subtitulo={
        nombrePrograma
          ? `${nombrePrograma}: postulaciones seleccionadas y la situación de su oferta.`
          : "Elige uno de tus programas para ver sus postulaciones seleccionadas."
      }
      cifras={
        programaId && !errorCandidatas ? (
          <div className="flex flex-wrap gap-x-12 gap-y-6">
            <Cifra etiqueta="Seleccionadas" valor={cifras.seleccionadas} detalle="postulaciones del programa" />
            <Cifra etiqueta="Ofertas pendientes" valor={cifras.pendientes} detalle="esperan respuesta" />
            <Cifra etiqueta="Aceptadas" valor={cifras.aceptadas} detalle="ofertas aceptadas" />
          </div>
        ) : undefined
      }
    >
      <div className="flex flex-col gap-8">
        {programas.length > 1 ? (
          <div className="max-w-sm">
            <SelectorPrograma programas={programas} seleccionado={programaId} />
          </div>
        ) : null}

        {errorCandidatas ? <Aviso tono="peligro">{errorCandidatas}</Aviso> : null}

        {programaId && !errorCandidatas ? (
          <SeccionPanel titulo="Postulaciones seleccionadas">
            <TablaResponsive
              titulo="Postulaciones seleccionadas"
              filas={candidatas}
              claveFila={(c) => c.postulacionId}
              vacio={
                <div className="flex flex-col gap-4">
                  <p>No hay postulaciones seleccionadas en este programa.</p>
                  <Aviso tono="info">{AVISO_DEPENDENCIA_S3}</Aviso>
                </div>
              }
              columnas={[
                { id: "postulante", encabezado: "Postulante", principal: true, celda: (c) => nombreCandidata(c) },
                { id: "cedula", encabezado: "Cédula", anchoRem: 9, celda: (c) => c.cedula ?? "—" },
                { id: "periodo", encabezado: "Periodo", anchoRem: 7, celda: (c) => c.codigoPeriodo },
                {
                  id: "situacion",
                  encabezado: "Situación",
                  anchoRem: 14,
                  celda: (c) => {
                    const s = situacionCandidata(c);
                    return <Estado texto={s.texto} tono={s.tono} />;
                  },
                },
              ]}
              acciones={(c) => {
                const accion = accionCandidata(c);
                if (accion?.tipo === "generar") {
                  return (
                    <Boton variante="secundario" className="h-10" onClick={() => setSeleccionada(c)}>
                      Generar oferta
                    </Boton>
                  );
                }
                if (accion?.tipo === "ver") {
                  return (
                    <Link
                      href={`/ofertas/${accion.ofertaId}`}
                      className="ascenso-focus text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
                    >
                      Ver oferta
                    </Link>
                  );
                }
                return null;
              }}
            />
          </SeccionPanel>
        ) : null}
      </div>

      <ModalGenerarOferta
        key={seleccionada?.postulacionId ?? "ninguna"}
        candidata={seleccionada}
        programa={programa}
        errorPrograma={errorPrograma}
        onCerrar={() => setSeleccionada(null)}
      />
    </FranjaEstado>
  );
}
