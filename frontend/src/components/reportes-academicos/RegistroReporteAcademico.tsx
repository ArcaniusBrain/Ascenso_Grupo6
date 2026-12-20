"use client";

import { useCallback, useState } from "react";
import { useRouter } from "next/navigation";
import { PanelReporteAcademico } from "@/components/reportes-academicos/PanelReporteAcademico";
import { Aviso } from "@/components/ui/Aviso";
import { Boton, type VarianteBoton } from "@/components/ui/Boton";

/** Mensaje tras registrar (texto técnico: la HU no fija uno; design D3). */
export const MENSAJE_REGISTRADO = "Reporte académico registrado.";

/**
 * Botón que abre el panel del reporte y, al registrarse, vuelve a cargar los datos del servidor (la tabla de reportes)
 * y confirma con un aviso de éxito.
 */
export function RegistroReporteAcademico({
  becaId,
  periodos,
  etiqueta,
  variante = "primario",
}: {
  becaId: string;
  periodos: readonly string[];
  etiqueta: string;
  variante?: VarianteBoton;
}) {
  const router = useRouter();
  const [abierto, setAbierto] = useState(false);
  const [registrado, setRegistrado] = useState(false);
  const cerrar = useCallback(() => setAbierto(false), []);

  return (
    <div className="flex flex-col-reverse gap-3 py-4 sm:flex-row sm:items-center sm:justify-end">
      {registrado ? (
        <Aviso tono="exito" className="sm:flex-1">
          {MENSAJE_REGISTRADO}
        </Aviso>
      ) : null}
      <Boton
        variante={variante}
        onClick={() => {
          setRegistrado(false);
          setAbierto(true);
        }}
      >
        {etiqueta}
      </Boton>
      <PanelReporteAcademico
        abierto={abierto}
        onCerrar={cerrar}
        becaId={becaId}
        periodos={periodos}
        titulo={etiqueta}
        onRegistrado={() => {
          setAbierto(false);
          setRegistrado(true);
          router.refresh();
        }}
      />
    </div>
  );
}
