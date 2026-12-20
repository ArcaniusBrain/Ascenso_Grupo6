"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { FranjaEstado } from "@/components/layout/FranjaEstado";
import { Aviso } from "@/components/ui/Aviso";
import { Boton } from "@/components/ui/Boton";
import { Campo } from "@/components/ui/Campo";
import { CampoSelect } from "@/components/ui/CampoSelect";
import { Estado } from "@/components/ui/Estado";
import { SeccionPanel } from "@/components/ui/SeccionPanel";
import { TablaResponsive, type ColumnaTabla } from "@/components/ui/TablaResponsive";
import { etiquetaEstadoBeca, tonoEstadoBeca } from "@/lib/becas/presentacion";
import { formatearMoneda } from "@/lib/formato";
import {
  MODOS_BUSQUEDA,
  columnasPorModo,
  consultaCriterio,
  encabezadoPersona,
  marcaAlcance,
  mensajeSinResultados,
  puedeAbrirBeca,
  quitarFiltro,
  type CriterioHistorial,
  type ModoBusqueda,
} from "@/lib/historial-becas/busqueda";
import type { UsuarioSesionPublico } from "@/lib/auth/session";
import type { ResultadoServidor } from "@/lib/bff/servidor";
import type { BecaHistorialItemDto, HistorialBecasResponse } from "@/lib/contratos/s4-becas";

const COLUMNAS: Record<string, ColumnaTabla<BecaHistorialItemDto>> = {
  persona: {
    id: "persona",
    encabezado: "Persona",
    principal: true,
    celda: (b) => (
      <span className="flex flex-col">
        <span>{b.nombrePostulante}</span>
        <span className="text-pequeno font-normal text-[var(--color-text-muted)]">{b.cedulaPostulante}</span>
      </span>
    ),
  },
  programa: { id: "programa", encabezado: "Programa", celda: (b) => b.nombrePrograma },
  periodo: { id: "periodo", encabezado: "Periodo", anchoRem: 7, celda: (b) => b.periodo },
  monto: {
    id: "monto",
    encabezado: "Monto del periodo",
    anchoRem: 10,
    alineacion: "fin",
    celda: (b) => formatearMoneda(b.montoPeriodo, b.moneda),
  },
  marca: { id: "marca", encabezado: "Marca", anchoRem: 7, celda: (b) => marcaAlcance(b.alcance) },
  estado: {
    id: "estado",
    encabezado: "Estado",
    anchoRem: 9,
    celda: (b) => <Estado texto={etiquetaEstadoBeca(b.estado)} tono={tonoEstadoBeca(b.estado)} />,
  },
  activa: {
    id: "activa",
    encabezado: "Beca activa",
    anchoRem: 10,
    celda: (b) => (b.cuentaComoActiva ? <Estado texto="Cuenta como activa" tono="exito" /> : "—"),
  },
};

/**
 * Buscador del historial de becas (HU-18.1; design «Historial de becas»): «Buscar por» Cédula · Programa · Periodo,
 * «Buscar» (único primario) y «Quitar filtro». Los resultados y los mensajes vienen de S4 tal cual; sin datos
 * socioeconómicos (Escenario 7).
 */
export function HistorialBecasVista({
  usuario,
  periodoActual,
  criterio,
  programas,
  errorProgramas,
  periodos,
  resultado,
}: {
  usuario: UsuarioSesionPublico;
  periodoActual: string | null;
  criterio: CriterioHistorial | null;
  programas: { id: string; nombre: string }[];
  errorProgramas: string | null;
  periodos: string[];
  resultado: ResultadoServidor<HistorialBecasResponse> | null;
}) {
  const router = useRouter();
  const [modo, setModo] = useState<ModoBusqueda>(criterio?.modo ?? "cedula");
  const [valor, setValor] = useState(criterio?.valor ?? "");
  const [errorCampo, setErrorCampo] = useState<string | null>(null);

  function buscar(e: FormEvent) {
    e.preventDefault();
    if (!valor.trim()) {
      // Texto de interfaz.
      setErrorCampo(modo === "cedula" ? "Escribe la cédula." : modo === "programa" ? "Elige un programa." : "Elige un periodo.");
      return;
    }
    setErrorCampo(null);
    router.push(`/becas/historial${consultaCriterio({ modo, valor })}`);
  }

  function limpiar() {
    const inicial = quitarFiltro();
    setModo(inicial.modo);
    setValor(inicial.valor);
    setErrorCampo(null);
    router.push(inicial.ruta);
  }

  const items = resultado?.ok ? resultado.datos.items : [];
  const sinResultados = resultado ? mensajeSinResultados(resultado) : null;
  const modoResultado = criterio?.modo ?? "cedula";
  const encabezado = modoResultado === "cedula" ? encabezadoPersona(items) : null;

  return (
    <FranjaEstado
      usuario={usuario}
      periodoActual={periodoActual}
      titulo="Historial de becas"
      subtitulo="Busca las becas por cédula, por programa o por periodo, incluidos los periodos anteriores."
    >
      <div className="flex flex-col gap-10">
        <form onSubmit={buscar} className="flex flex-col gap-5" noValidate>
          <fieldset className="flex flex-col gap-2">
            <legend className="mb-2 text-etiqueta font-medium text-[var(--color-text-secondary)]">Buscar por</legend>
            <div className="inline-flex w-fit rounded-[var(--radius-md)] border border-[var(--color-border-strong)] p-1">
              {MODOS_BUSQUEDA.map((m) => (
                <button
                  key={m.id}
                  type="button"
                  aria-pressed={modo === m.id}
                  onClick={() => {
                    setModo(m.id);
                    setValor("");
                    setErrorCampo(null);
                  }}
                  className={`ascenso-focus h-9 cursor-pointer rounded-[var(--radius-sm)] px-4 text-etiqueta font-semibold transition-colors ${
                    modo === m.id
                      ? "bg-[var(--color-bg-brand-soft)] text-[var(--color-text-brand)]"
                      : "text-[var(--color-text-secondary)] hover:bg-[var(--color-bg-subtle)]"
                  }`}
                >
                  {m.etiqueta}
                </button>
              ))}
            </div>
          </fieldset>

          <div className="flex flex-col gap-4 md:flex-row md:items-start">
            <div className="w-full md:max-w-sm">
              {modo === "cedula" ? (
                <Campo
                  etiqueta="Cédula"
                  placeholder="V-12345678"
                  value={valor}
                  onChange={(e) => setValor(e.target.value)}
                  error={errorCampo ?? undefined}
                />
              ) : modo === "programa" ? (
                <CampoSelect
                  etiqueta="Programa"
                  value={valor}
                  onChange={(e) => setValor(e.target.value)}
                  placeholder="Elige un programa"
                  opciones={programas.map((p) => ({ valor: p.id, etiqueta: p.nombre }))}
                  error={errorCampo ?? undefined}
                />
              ) : (
                <CampoSelect
                  etiqueta="Periodo"
                  value={valor}
                  onChange={(e) => setValor(e.target.value)}
                  placeholder="Elige un periodo"
                  opciones={periodos.map((p) => ({ valor: p, etiqueta: p === periodoActual ? `${p} (actual)` : p }))}
                  error={errorCampo ?? undefined}
                />
              )}
            </div>
            <div className="flex gap-3 md:pt-7">
              <Boton type="submit">Buscar</Boton>
              {criterio || valor ? (
                <Boton variante="secundario" onClick={limpiar}>
                  Quitar filtro
                </Boton>
              ) : null}
            </div>
          </div>
        </form>

        {errorProgramas && modo === "programa" ? <Aviso tono="peligro">{errorProgramas}</Aviso> : null}

        {sinResultados ? <Aviso tono={sinResultados.tono}>{sinResultados.texto}</Aviso> : null}

        {criterio && items.length > 0 ? (
          <SeccionPanel titulo={encabezado ?? "Becas encontradas"}>
            <TablaResponsive
              titulo="Historial de becas"
              filas={items}
              claveFila={(b) => `${b.becaId}-${b.periodo}`}
              vacio={null}
              columnas={columnasPorModo(modoResultado).map((id) =>
                id === "programa" && modoResultado === "cedula" ? { ...COLUMNAS.programa, principal: true } : COLUMNAS[id]
              )}
              acciones={(b) =>
                puedeAbrirBeca(b, usuario) ? (
                  <Link
                    href={`/becas/${b.becaId}`}
                    className="ascenso-focus text-etiqueta font-semibold text-[var(--color-text-brand)] hover:underline"
                  >
                    Abrir beca
                  </Link>
                ) : null
              }
            />
          </SeccionPanel>
        ) : null}
      </div>
    </FranjaEstado>
  );
}
