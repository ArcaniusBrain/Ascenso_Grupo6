"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { CampoArea } from "@/components/ui/CampoArea";
import { Estado } from "@/components/ui/Estado";
import { PanelLateral } from "@/components/ui/PanelLateral";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { llamarApiBff } from "@/lib/bff/client";
import type { PoliticaConsecuenciasDto } from "@/lib/contratos/s2-permanencia";
import { mensajeDeError } from "@/lib/otp/confirmacion";
import { CONSECUENCIAS_POR_GRAVEDAD } from "@/lib/permanencia/etiquetas";
import { cuerpoPolitica, modeloDesdeDto } from "@/lib/permanencia/politica";

/**
 * «Política de consecuencias» del programa (RF-25, HU-25.1 pasos 1 a 3; design §2 y §4). Solo la recibe el coordinador
 * del programa o Dirección: la página no la pinta si S2 responde 403 (E7). Sin condiciones de permanencia muestra el
 * literal de E9 y remite al panel de condiciones de la misma página. El formulario va en el panel lateral, como toda
 * acción con formulario (decisión del 20-dic-2026).
 */
export function PoliticaConsecuenciasSeccion({ politicaInicial }: { politicaInicial: PoliticaConsecuenciasDto }) {
  const router = useRouter();
  const [politica, setPolitica] = useState(politicaInicial);
  const [abierto, setAbierto] = useState(false);
  const [marcadas, setMarcadas] = useState<string[]>([]);
  const [descripcion, setDescripcion] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [guardada, setGuardada] = useState(false);

  const modelo = modeloDesdeDto(politica);

  function abrir() {
    setMarcadas(politica.contempladas ?? []);
    setDescripcion(politica.descripcion ?? "");
    setError(null);
    setGuardada(false);
    setAbierto(true);
  }

  function alternar(codigo: string, marcada: boolean) {
    setMarcadas((actual) => (marcada ? [...actual, codigo] : actual.filter((c) => c !== codigo)));
  }

  async function guardar(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    setGuardando(true);
    setError(null);
    try {
      const actualizada = await llamarApiBff<PoliticaConsecuenciasDto>(
        `/api/v1/programas/${encodeURIComponent(politica.programaId)}/politica-consecuencias`,
        { method: "PUT", body: cuerpoPolitica(marcadas, descripcion) }
      );
      setPolitica(actualizada);
      setAbierto(false);
      setGuardada(true);
      router.refresh();
    } catch (err) {
      // E2 y el resto: el mensaje del sistema tal cual.
      setError(mensajeDeError(err));
    } finally {
      setGuardando(false);
    }
  }

  if (modelo.tipo === "sinCondiciones") {
    return (
      <SeccionPanel titulo="Política de consecuencias">
        <div className="flex flex-col gap-3 py-5">
          <p className="text-cuerpo text-[var(--color-text-secondary)]">{modelo.mensaje}</p>
          <a
            href={modelo.enlace}
            className="ascenso-focus self-start text-cuerpo font-semibold text-[var(--color-text-brand)] hover:underline"
          >
            Ir a las condiciones de permanencia
          </a>
        </div>
      </SeccionPanel>
    );
  }

  if (modelo.tipo !== "politica") {
    return null;
  }

  return (
    <>
      <SeccionPanel
        titulo="Política de consecuencias"
        accion={
          <Boton variante="terciario" onClick={abrir}>
            Configurar política
          </Boton>
        }
      >
        <div className="flex flex-col gap-4 py-5">
          {guardada ? <Aviso tono="exito">Política de consecuencias guardada.</Aviso> : null}
          {modelo.vacio ? (
            <p className="text-cuerpo text-[var(--color-text-secondary)]">{modelo.vacio}</p>
          ) : (
            <>
              {modelo.contempladas.length > 0 ? (
                <ul className="flex flex-wrap gap-2" aria-label="Consecuencias contempladas, de menor a mayor gravedad">
                  {modelo.contempladas.map((c) => (
                    <li key={c.codigo}>
                      <Estado texto={c.etiqueta} tono="info" />
                    </li>
                  ))}
                </ul>
              ) : null}
              {modelo.descripcion ? (
                <p className="whitespace-pre-line text-cuerpo text-[var(--color-text-secondary)]">{modelo.descripcion}</p>
              ) : null}
            </>
          )}
        </div>
      </SeccionPanel>

      <PanelLateral
        abierto={abierto}
        onCerrar={() => setAbierto(false)}
        titulo="Política de consecuencias"
        bloquearCierre={guardando}
      >
        <form onSubmit={guardar} className="flex flex-col gap-6">
          <p className="text-cuerpo text-[var(--color-text-secondary)]">
            Marca las consecuencias que contempla el programa ante un incumplimiento. Van de menor a mayor gravedad y no
            tienen que aplicarse en orden.
          </p>
          <fieldset className="flex flex-col gap-3">
            <legend className="pb-2 text-etiqueta font-medium text-[var(--color-text-secondary)]">Consecuencias contempladas</legend>
            {CONSECUENCIAS_POR_GRAVEDAD.map((c) => (
              <label key={c.codigo} className="flex cursor-pointer items-center gap-3 text-cuerpo text-[var(--color-text-primary)]">
                <input
                  type="checkbox"
                  className="ascenso-focus size-4 accent-[var(--color-bg-brand)]"
                  checked={marcadas.includes(c.codigo)}
                  onChange={(e) => alternar(c.codigo, e.target.checked)}
                />
                {c.etiqueta}
              </label>
            ))}
          </fieldset>
          <CampoArea
            etiqueta="Descripción de la política"
            ayuda="Opcional."
            value={descripcion}
            onChange={(e) => setDescripcion(e.target.value)}
          />
          {error ? <Aviso tono="peligro">{error}</Aviso> : null}
          <div className="flex flex-col-reverse gap-3 sm:flex-row">
            <Boton variante="secundario" anchoCompleto onClick={() => setAbierto(false)} disabled={guardando}>
              Cancelar
            </Boton>
            <Boton type="submit" anchoCompleto cargando={guardando}>
              Guardar política
            </Boton>
          </div>
        </form>
      </PanelLateral>
    </>
  );
}
